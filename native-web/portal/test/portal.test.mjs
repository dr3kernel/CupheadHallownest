import test from "node:test";
import assert from "node:assert/strict";
import { DatabaseSync } from "node:sqlite";
import { mkdtemp, mkdir, readFile, rm, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { tmpdir } from "node:os";
import { gzipSync } from "node:zlib";
import { createWorker } from "../src/worker.mjs";
import { hash, newToken, playerName } from "../src/identity.mjs";
import { stageUnity } from "../tools/stage-unity.mjs";

const sql = await readFile(new URL("../migrations/0001_portal.sql", import.meta.url), "utf8");
const origin = "https://horizon.example";
const playerPrefix = "__Host-horizon_player=";
const adminPrefix = "__Host-horizon_admin=";

function database(sqlite) {
  return {
    prepare(source) {
      return {
        bind(...args) {
          const statement = sqlite.prepare(source);
          // D1 binds numbered placeholders positionally. node:sqlite exposes ?N by name.
          const values = /\?\d/.test(source) ? [Object.fromEntries(args.map((value, index) => [`?${index + 1}`, value]))] : args;
          return {
            first: async () => statement.get(...values) || null,
            all: async () => ({ results: statement.all(...values) }),
            run: async () => ({ results: statement.all(...values) }),
          };
        },
      };
    },
    async batch(statements) {
      sqlite.exec("BEGIN");
      try {
        const results = [];
        for (const statement of statements) results.push(await statement.all());
        sqlite.exec("COMMIT");
        return results;
      } catch (error) { sqlite.exec("ROLLBACK"); throw error; }
    },
  };
}

function rateLimit(maximum) {
  const attempts = new Map();
  return {
    async limit({ key }) {
      const count = (attempts.get(key) || 0) + 1;
      attempts.set(key, count);
      return { success: count <= maximum };
    },
  };
}

async function fixture(t) {
  let now = 1700000000;
  const sqlite = new DatabaseSync(":memory:");
  t.after(() => sqlite.close());
  sqlite.exec(sql);
  const invite = newToken();
  const admin = newToken();
  sqlite.prepare("INSERT INTO invites (id, name, name_key, token_hash, expires_at) VALUES (?, ?, ?, ?, ?)")
    .run("a", "Ana D'Ávila", "ana d'ávila", await hash(invite), now + 86400);
  const assets = new Map([
    ["/index.html", "Horizon"], ["/private/admin.html", "Jogadores"],
    ["/private/admin-login.html", "Chave"], ["/private/play.html", "Canvas"],
  ]);
  const env = {
    DB: database(sqlite), ADMIN_TOKEN: admin, LOGIN_LIMIT: rateLimit(8), API_LIMIT: rateLimit(60),
    ASSETS: {
      async fetch(request) {
        assert(!request.headers.has("Cookie"), "A sessão não é encaminhada ao binding de arquivos");
        const value = assets.get(new URL(request.url).pathname);
        return new Response(request.method === "HEAD" ? null : value || null, { status: value ? 200 : 404 });
      },
    },
  };
  const worker = createWorker(() => now);
  function call(path, { method = "GET", body, session, etag, from = origin, ip = "192.0.2.10" } = {}) {
    const headers = { "CF-Connecting-IP": ip, Origin: from };
    if (session) headers.Cookie = session;
    if (etag) headers["If-None-Match"] = etag;
    if (body !== undefined) headers["Content-Type"] = "application/json";
    return worker.fetch(new Request(new URL(path, origin), {
      method, headers, body: body === undefined ? undefined : JSON.stringify(body),
    }), env);
  }
  function login(name = "Ana D'Ávila", code = invite, extra = {}) {
    return call("/api/player/login", { method: "POST", body: { name, invite: code }, ...extra });
  }
  function loginAdmin(token = admin) {
    return call("/api/admin/login", { method: "POST", body: { token } });
  }
  async function players(session) {
    const response = await call("/api/admin/players", { session });
    assert.equal(response.status, 200);
    return (await response.json()).players;
  }
  return { env, sqlite, assets, invite, login, loginAdmin, call, players, now: () => now, advance: (seconds) => { now += seconds; } };
}

function session(response, prefix) {
  assert.equal(response.status, 200);
  const header = response.headers.get("Set-Cookie");
  assert(header.startsWith(prefix));
  for (const flag of ["Secure", "HttpOnly", "SameSite=Strict", "Path=/"])
    assert(header.split("; ").includes(flag));
  return header.split(";")[0];
}

test("redirects HTTP to HTTPS and keeps private files behind their exact routes", async (t) => {
  const { call } = await fixture(t);
  const redirected = await call("http://horizon.example/admin");
  assert.equal(redirected.status, 308);
  assert.equal(redirected.headers.get("Location"), origin + "/admin");
  assert.equal((await call("/")).headers.get("Strict-Transport-Security"), "max-age=31536000");
  assert.equal((await call("/admin")).headers.get("Location"), "/admin/login");
  assert.equal((await call("/play")).headers.get("Location"), "/");
  assert.equal((await call("/admin/login")).status, 200);
  for (const path of ["/private/admin.html", "/%70rivate/admin.html", "/admin.html", "/private/play.html", "/game/_media-map.json"])
    assert.equal((await call(path)).status, 404);
});

test("validates name and invite together, then rotates the player's session", async (t) => {
  const { call, login, sqlite } = await fixture(t);
  assert.equal((await login("Outro nome")).status, 401);
  assert.equal((await login("Ana D'Ávila", newToken())).status, 401);
  const first = session(await login("  ANA  D'ÁVILA "), playerPrefix);
  const second = session(await login(), playerPrefix);
  assert.notEqual(first, second);
  assert.equal((await call("/api/player/session", { session: first })).status, 401);
  const response = await call("/api/player/session", { session: second });
  assert.equal(response.headers.get("Cache-Control"), "no-store");
  assert.equal((await response.json()).buildReady, false);
  const stored = sqlite.prepare("SELECT token_hash FROM sessions").get().token_hash;
  assert.equal(stored, await hash(second.slice(playerPrefix.length)));
});

test("admin auth is separate, checks the current secret and applies logout and expiry", async (t) => {
  const { call, login, loginAdmin, advance, env } = await fixture(t);
  const player = session(await login(), playerPrefix);
  assert.equal((await call("/api/admin/players", { session: player })).status, 401);
  assert.equal((await loginAdmin(newToken())).status, 401);
  const admin = session(await loginAdmin(), adminPrefix);
  assert.equal((await call("/admin", { session: admin })).status, 200);
  assert.equal((await call("/api/player/session", { session: admin })).status, 401);
  assert.equal((await call("/api/admin/logout", { method: "POST", session: admin })).status, 204);
  assert.equal((await call("/api/admin/players", { session: admin })).status, 401);
  const expiring = session(await loginAdmin(), adminPrefix);
  const rotating = session(await loginAdmin(), adminPrefix);
  advance(1800);
  assert.equal((await call("/api/admin/players", { session: expiring })).status, 401);
  const current = session(await loginAdmin(), adminPrefix);
  env.ADMIN_TOKEN = newToken();
  assert.equal((await call("/api/admin/players", { session: current })).status, 401);
  assert.equal((await call("/api/admin/players", { session: rotating })).status, 401);
});

test("heartbeat updates persistent last access and derives online status", async (t) => {
  const { call, login, loginAdmin, players, now, advance } = await fixture(t);
  const admin = session(await loginAdmin(), adminPrefix);
  assert.deepEqual(await players(admin), [{ name: "Ana D'Ávila", online: false, lastSeenAt: null }]);
  const player = session(await login(), playerPrefix);
  const heartbeat = () => call("/api/player/heartbeat", { method: "POST", session: player });
  const loginTime = now();
  advance(15);
  assert.equal((await heartbeat()).status, 204);
  assert.deepEqual(await players(admin), [{ name: "Ana D'Ávila", online: true, lastSeenAt: loginTime }]);
  advance(105);
  assert.equal((await heartbeat()).status, 204);
  const activeAt = now();
  assert.deepEqual(await players(admin), [{ name: "Ana D'Ávila", online: true, lastSeenAt: activeAt }]);
  advance(360);
  assert.deepEqual(await players(admin), [{ name: "Ana D'Ávila", online: false, lastSeenAt: activeAt }]);
  await heartbeat();
  assert.equal((await call("/api/player/logout", { method: "POST", session: player })).status, 204);
  assert.equal((await heartbeat()).status, 401);
  assert.deepEqual(await players(admin), [{ name: "Ana D'Ávila", online: false, lastSeenAt: now() }]);
});

test("expired or revoked invites cannot authorize logins, heartbeats or asset requests", async (t) => {
  const { assets, call, login, sqlite, now, advance } = await fixture(t);
  assets.set("/game/build.json", "{}");
  sqlite.prepare("UPDATE invites SET expires_at = ?").run(now() + 9);
  const response = await login();
  assert.match(response.headers.get("Set-Cookie"), /Max-Age=9;/);
  const player = session(response, playerPrefix);
  advance(9);
  assert.equal((await call("/game/build.json", { session: player })).status, 401);
  assert.equal((await login()).status, 401);
  sqlite.prepare("UPDATE invites SET expires_at = ?").run(now() + 86400);
  const active = session(await login(), playerPrefix);
  advance(8 * 3600);
  assert.equal((await call("/api/player/session", { session: active })).status, 401);
  const next = session(await login(), playerPrefix);
  sqlite.prepare("UPDATE invites SET revoked_at = ?").run(now());
  assert.equal((await call("/api/player/heartbeat", { method: "POST", session: next })).status, 401);
  assert.equal((await call("/game/build.json", { session: next })).status, 401);
  assert.equal((await login()).status, 401);
});

test("rate limits authenticated APIs and login attempts per client and checks request origin", async (t) => {
  const { call, invite, login } = await fixture(t);
  assert.equal((await login(undefined, undefined, { from: "https://elsewhere.example" })).status, 403);
  assert.equal((await call("/api/player/login")).status, 405);
  assert.equal((await call("/api/player/login", { method: "POST", body: { name: "a".repeat(2048), invite } })).status, 400);
  for (let index = 0; index < 7; index++) assert.equal((await login("Outra", invite)).status, 401);
  const limited = await login();
  assert.equal(limited.status, 429);
  assert.equal(limited.headers.get("Retry-After"), "60");
  assert.equal((await login(undefined, undefined, { ip: "192.0.2.12" })).status, 200);
  for (let index = 0; index < 60; index++) assert.equal((await call("/api/player/session")).status, 401);
  assert.equal((await call("/api/player/session")).status, 429);
});

test("Unity staging reconstructs compressed assets and revalidates only the current version and session", async (t) => {
  const { call, login, assets, sqlite, now } = await fixture(t);
  const dir = await mkdtemp(join(tmpdir(), "horizon-"));
  t.after(() => rm(dir, { recursive: true, force: true }));
  const source = join(dir, "source");
  const destination = join(dir, "game");
  const scratch = join(dir, "scratch");
  await mkdir(join(source, "Build"), { recursive: true });
  const wasm = gzipSync(Buffer.from("synthetic-wasm-bytes-that-must-not-change"));
  for (const [name, value] of Object.entries({
    "h.loader.js": "// loader", "h.framework.js": "// fw", "h.data": "test", "h.wasm.gz": wasm,
  })) await writeFile(join(source, "Build", name), value);
  await mkdir(join(source, "StreamingAssets"));
  await writeFile(join(source, "StreamingAssets", "intro.webm"), "video fixture");
  const report = await stageUnity(source, null, null, 32, 20, true);
  assert.equal(report.fitsPortalStaticAssets, true);
  assert.equal(report.resources.find(({ path }) => path === "Build/h.wasm.gz").parts, Math.ceil(wasm.length / 20));
  const overBudget = await stageUnity(source, null, null, 5, 1, true);
  assert.equal(overBudget.fitsPortalStaticAssets, false);
  assert.deepEqual(overBudget.oversized, ["Build/h.wasm.gz"]);
  await stageUnity(source, destination, scratch, 32, 20);
  await assert.rejects(stageUnity(source, destination, scratch), /destino já existe/);
  const manifest = await readFile(join(destination, "build.json"), "utf8");
  const media = await readFile(join(destination, "_media-map.json"), "utf8");
  const { codeUrl, loaderUrl, streamingAssetsUrl } = JSON.parse(manifest);
  const { version, entries } = JSON.parse(media);
  const prefix = "/game/v/" + version + "/";
  const parts = entries["Build/h.wasm.gz"].parts.map((part) => prefix + part);
  assert(parts.length > 1);
  assets.set("/game/build.json", manifest);
  assets.set("/game/_media-map.json", media);
  assets.set(loaderUrl, "// loader");
  for (const part of parts) assets.set(part, await readFile(join(destination, part.slice("/game/".length))));
  assert.equal((await call("/game/build.json")).status, 401);
  assert.equal((await call(codeUrl)).status, 401);
  const player = session(await login(), playerPrefix);
  assert.equal((await (await call("/api/player/session", { session: player })).json()).buildReady, true);
  assert.equal((await call("/play", { session: player })).status, 200);
  assert.equal((await call(parts[0], { session: player })).status, 404);
  const videoUrl = streamingAssetsUrl + "/intro.webm";
  assets.set(videoUrl, "video fixture");
  const videoResponse = await call(videoUrl, { session: player });
  assert.equal(videoResponse.headers.get("Content-Type"), "video/webm");
  assert.equal(await videoResponse.text(), "video fixture");
  const response = await call(codeUrl, { session: player });
  assert.equal(response.status, 200);
  assert.equal(response.headers.get("Content-Type"), "application/wasm");
  assert.equal(response.headers.get("Content-Encoding"), "gzip");
  assert.equal(response.headers.get("Cache-Control"), "private, no-cache");
  assert.equal(response.headers.get("Vary"), "Cookie");
  assert.deepEqual(Buffer.from(await response.arrayBuffer()), wasm);
  assert.equal((await call(codeUrl, { session: player, method: "HEAD" })).body, null);
  const etag = response.headers.get("ETag");
  assert.match(etag, /^"[a-f0-9]{64}"$/);
  const validation = await call(codeUrl, { session: player, etag: '"other", W/' + etag });
  assert.equal(validation.status, 304);
  assert.equal(validation.body, null);
  assert.equal(validation.headers.get("ETag"), etag);
  assert.equal(validation.headers.get("Cache-Control"), "private, no-cache");
  assert.equal((await call(codeUrl, { session: player, method: "HEAD", etag })).status, 304);
  assert.equal((await call(codeUrl, { etag })).status, 401);

  const secondInvite = newToken();
  sqlite.prepare("INSERT INTO invites (id, name, name_key, token_hash, expires_at) VALUES (?, ?, ?, ?, ?)")
    .run("b", "Bruna", "bruna", await hash(secondInvite), now() + 86400);
  const secondPlayer = session(await login("Bruna", secondInvite), playerPrefix);
  const differentSession = await call(codeUrl, { session: secondPlayer, etag });
  assert.equal(differentSession.status, 200);
  assert.notEqual(differentSession.headers.get("ETag"), etag);
  await differentSession.body.cancel();
  const manifestTag = (await call("/game/build.json", { session: player, method: "HEAD" })).headers.get("ETag");
  assert.equal((await call("/game/build.json", { session: player, etag: manifestTag })).status, 304);

  await writeFile(join(source, "StreamingAssets", "intro.webm"), "video changed");
  const changed = join(dir, "changed");
  const next = await stageUnity(source, changed, scratch, 32, 20);
  assert.notEqual(next.version, version);
  assets.set("/game/build.json", await readFile(join(changed, "build.json"), "utf8"));
  assets.set("/game/_media-map.json", await readFile(join(changed, "_media-map.json"), "utf8"));
  assert.equal((await call(codeUrl, { session: player, etag })).status, 404);
  const refreshed = await call("/game/build.json", { session: player, etag: manifestTag });
  assert.equal(refreshed.status, 200);
  assert.notEqual(refreshed.headers.get("ETag"), manifestTag);
  const newCode = (await refreshed.json()).codeUrl;
  assert.notEqual(newCode, codeUrl);
  assert.notEqual((await call(newCode, { session: player, etag, method: "HEAD" })).headers.get("ETag"), etag);
  assert.equal((await call("/api/player/logout", { session: player, method: "POST" })).status, 204);
  assert.equal((await call("/game/build.json", { session: player, etag: manifestTag })).status, 401);
});

test("normalizes names consistently across the Worker and invite provisioning", () => {
  assert.deepEqual(playerName("  Ａna   D'ÁVILA "), { display: "Ana D'ÁVILA", key: "ana d'ávila" });
  assert.equal(playerName("A"), null);
  assert.equal(playerName("A\u0000B"), null);
});
