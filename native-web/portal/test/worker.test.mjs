import test from "node:test";
import assert from "node:assert/strict";
import { mkdtemp, mkdir, readFile, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";
import { gzipSync, gunzipSync } from "node:zlib";
import { createHash } from "node:crypto";
import { Miniflare, convertV4MiniflareOptions } from "miniflare";
import { hash, newToken, playerName } from "../src/identity.mjs";

test("workerd serves private assets and executes D1, rate-limit and compressed Unity bindings", async (t) => {
  const root = fileURLToPath(new URL("../", import.meta.url));
  const config = JSON.parse(await readFile(join(root, "wrangler.jsonc"), "utf8"));
  const temporary = await mkdtemp(join(tmpdir(), "horizon-workerd-"));
  t.after(() => rm(temporary, { recursive: true, force: true }));
  const wasm = Buffer.from([0, 97, 115, 109, 1, 0, 0, 0]);
  const compressed = gzipSync(wasm);
  const key = await hash("fixture");
  const version = await hash("build");
  const prefix = "/game/v/" + version + "/";
  const parts = [0, 1].map((part) => `_chunks/${key}-${part}.bin`);
  const relative = "Build/fixture.wasm.gz";
  const route = prefix + relative;
  const sha256 = createHash("sha256").update(compressed).digest("hex");
  const files = {
    "/index.html": "Portal", "/private/admin.html": "Presença",
    "/game/build.json": JSON.stringify({ codeUrl: route }),
    "/game/_media-map.json": JSON.stringify({ version, entries: { [relative]: { sha256, size: compressed.length, parts } } }),
    [prefix + parts[0]]: compressed.subarray(0, 7), [prefix + parts[1]]: compressed.subarray(7),
  };
  for (const [path, value] of Object.entries(files)) {
    const file = join(temporary, path);
    await mkdir(dirname(file), { recursive: true });
    await writeFile(file, value);
  }
  const admin = newToken();
  const runtime = new Miniflare(convertV4MiniflareOptions({
    name: config.name,
    modules: [config.main, "src/db.mjs", "src/game.mjs", "src/identity.mjs"]
      .map((path) => ({ type: "ESModule", path: join(root, path) })),
    modulesRoot: root,
    compatibilityDate: config.compatibility_date,
    assets: {
      directory: temporary, binding: config.assets.binding, run_worker_first: config.assets.run_worker_first,
      assetConfig: { html_handling: config.assets.html_handling },
      routerConfig: { has_user_worker: true, invoke_user_worker_ahead_of_assets: config.assets.run_worker_first },
    },
    d1Databases: { DB: "test" },
    ratelimits: Object.fromEntries(config.ratelimits.map(({ name, ...binding }) => [name, binding])),
    bindings: { ADMIN_TOKEN: admin },
  }));
  try {
    const database = await runtime.getD1Database("DB", config.name);
    const sql = await readFile(join(root, "migrations/0001_portal.sql"), "utf8");
    await database.batch(sql.split(";").filter((statement) => statement.trim()).map((statement) => database.prepare(statement)));
    const invite = newToken();
    const name = playerName("Luísa");
    await database.prepare("INSERT INTO invites (id, name, name_key, token_hash, expires_at) VALUES (?, ?, ?, ?, unixepoch() + 3600)")
      .bind("test-invite", name.display, name.key, await hash(invite)).run();
    const origin = "https://horizon.test";
    async function call(path, options) {
      return runtime.dispatchFetch(origin + path, { redirect: "manual", ...options });
    }
    async function login(path, payload) {
      const response = await call(path, {
        method: "POST", headers: { Origin: origin, "Content-Type": "application/json" }, body: JSON.stringify(payload),
      });
      assert.equal(response.status, 200, await response.text());
      return response.headers.get("Set-Cookie").split(";")[0];
    }

    assert.equal(await (await call("/")).text(), "Portal");
    assert.equal((await call("/private/admin.html")).status, 404);
    assert.equal((await call("/admin")).headers.get("Location"), "/admin/login");
    assert.equal((await call("/game/build.json")).status, 401);
    const player = await login("/api/player/login", { name: name.display, invite });
    const operator = await login("/api/admin/login", { token: admin });
    assert.equal(await (await call("/admin", { headers: { Cookie: operator } })).text(), "Presença");
    const roster = await (await call("/api/admin/players", { headers: { Cookie: operator } })).json();
    assert.equal(roster.players[0].name, name.display);
    assert.equal(roster.players[0].online, true);
    assert.equal((await call("/api/player/heartbeat", { method: "POST", headers: { Origin: origin, Cookie: player } })).status, 204);
    const playerInfo = await (await call("/api/player/session", { headers: { Cookie: player } })).json();
    assert.equal(playerInfo.buildReady, true);
    assert.equal((await call(prefix + parts[0], { headers: { Cookie: player } })).status, 404);
    const resource = await call(route, { headers: { Cookie: player, "Accept-Encoding": "gzip" } });
    assert.equal(resource.status, 200);
    assert.equal(resource.headers.get("Content-Type"), "application/wasm");
    const bytes = Buffer.from(await resource.arrayBuffer());
    // The local fetch bridge can decode the response and remove the encoding header.
    assert.deepEqual(resource.headers.get("Content-Encoding") === "gzip" ? gunzipSync(bytes) : bytes, wasm);
    const tag = resource.headers.get("ETag");
    assert.equal((await call(route, { headers: { Cookie: player, "If-None-Match": tag } })).status, 304);
    assert.equal((await call(route, { headers: { "If-None-Match": tag } })).status, 401);
  } finally {
    await runtime.dispose();
  }
});
