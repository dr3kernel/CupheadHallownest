import assert from "node:assert/strict";
import { createHash, randomUUID } from "node:crypto";
import { createReadStream } from "node:fs";
import { cp, mkdir, readFile, readdir, writeFile } from "node:fs/promises";
import { join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { createBrotliDecompress, createGunzip } from "node:zlib";
import { hash, newToken, playerName } from "../src/identity.mjs";
import { checkBrowser } from "./check-browser.mjs";
import { stageUnity } from "./stage-unity.mjs";

async function digest(stream) {
  const result = createHash("sha256");
  for await (const chunk of stream) result.update(chunk);
  return result.digest("hex");
}

const [source, output, chromePath, option] = process.argv.slice(2);
if (!source || !output || (option && option !== "--reuse-staging"))
  throw new Error("Usage: node tools/verify-unity-local.mjs <player> <output> [chrome.exe] [--reuse-staging]");
const reuse = option === "--reuse-staging";
const root = fileURLToPath(new URL("../", import.meta.url));
const playerDirectory = resolve(source);
const work = resolve(output);
const chrome = chromePath && resolve(chromePath);
if (!reuse) await mkdir(work);
process.chdir(work);
const { Miniflare, convertV4MiniflareOptions } = await import("miniflare");
const directory = join(work, "public");
const portalAssets = join(root, "public");
if (!reuse) {
  await cp(portalAssets, directory, {
    recursive: true,
    filter: (path) => path !== join(portalAssets, "game"),
  });
}
const config = JSON.parse(await readFile(join(root, "wrangler.jsonc"), "utf8"));
let staged;
if (reuse) {
  const index = JSON.parse(await readFile(join(directory, "game/_media-map.json"), "utf8"));
  const entries = Object.values(index.entries);
  staged = { files: 2 + entries.reduce((count, entry) => count + Math.max(1, entry.parts.length), 0),
    split: entries.filter((entry) => entry.parts.length > 0).length, version: index.version };
} else {
  staged = await stageUnity(playerDirectory, join(directory, "game"), join(work, "staging"));
}
const admin = newToken();
const runtime = new Miniflare(convertV4MiniflareOptions({
  name: config.name,
  modules: [config.main, "src/db.mjs", "src/game.mjs", "src/identity.mjs"]
    .map((path) => ({ type: "ESModule", path: join(root, path) })),
  modulesRoot: root,
  compatibilityDate: config.compatibility_date,
  assets: {
    directory, binding: config.assets.binding, run_worker_first: config.assets.run_worker_first,
    assetConfig: { html_handling: config.assets.html_handling },
    routerConfig: { has_user_worker: true, invoke_user_worker_ahead_of_assets: config.assets.run_worker_first },
  },
  d1Databases: { DB: "local-campaign-check" },
  ratelimits: Object.fromEntries(config.ratelimits.map(({ name, ...binding }) => [name, binding])),
  bindings: { ADMIN_TOKEN: admin },
}));

try {
  const database = await runtime.getD1Database("DB", config.name);
  const sql = await readFile(join(root, "migrations/0001_portal.sql"), "utf8");
  await database.batch(sql.split(";").filter((statement) => statement.trim()).map((statement) => database.prepare(statement)));
  async function createInvite(label) {
    const invite = newToken();
    const name = playerName(label);
    await database.prepare("INSERT INTO invites (id, name, name_key, token_hash, expires_at) VALUES (?, ?, ?, ?, unixepoch() + 3600)")
      .bind(randomUUID(), name.display, name.key, await hash(invite)).run();
    return { name: name.display, invite };
  }
  const playerInvite = await createInvite("Validação Local");
  const origin = "https://horizon.test";
  async function call(path, options) {
    return runtime.dispatchFetch(origin + path, {
      redirect: "manual", signal: AbortSignal.timeout(180000), ...options,
    });
  }
  async function login(route, data) {
    const response = await call(route, {
      method: "POST",
      headers: { Origin: origin, "Content-Type": "application/json" },
      body: JSON.stringify(data),
    });
    assert.equal(response.status, 200);
    return response.headers.get("Set-Cookie").split(";")[0];
  }

  assert.equal((await call("/game/build.json")).status, 401);
  const anonymousPlay = await call("/play");
  assert.equal(anonymousPlay.status, 303);
  assert.equal(anonymousPlay.headers.get("Location"), "/");
  const player = await login("/api/player/login", playerInvite);
  const operator = await login("/api/admin/login", { token: admin });
  const headers = { Cookie: player, Origin: origin };
  const play = await call("/play", { headers });
  assert.equal(play.status, 200);
  assert.match(await play.text(), /id="game-canvas"/);
  const session = await call("/api/player/session", { headers });
  assert.equal(session.status, 200);
  assert.equal((await session.json()).buildReady, true);
  assert.equal((await call("/api/player/heartbeat", { method: "POST", headers })).status, 204);
  const status = await (await call("/api/admin/players", { headers: { Cookie: operator } })).json();
  assert.equal(status.players[0].name, playerInvite.name);
  assert.equal(status.players[0].online, true);

  const manifestResponse = await call("/game/build.json", { headers });
  assert.equal(manifestResponse.status, 200);
  const manifest = await manifestResponse.json();
  const manifestTag = manifestResponse.headers.get("ETag");
  assert.match(manifestTag, /^"[a-f0-9]{64}"$/);
  const revalidate = await call("/game/build.json", { headers: { ...headers, "If-None-Match": manifestTag } });
  assert.equal(revalidate.status, 304);
  assert.equal(revalidate.headers.get("Cache-Control"), "private, no-cache");
  assert.equal(revalidate.headers.get("Vary"), "Cookie");
  assert.equal((await call("/game/build.json", { headers: { "If-None-Match": manifestTag } })).status, 401);
  const other = await login("/api/player/login", await createInvite("Revalidação isolada"));
  const otherManifest = await call("/game/build.json", {
    method: "HEAD", headers: { Cookie: other, "If-None-Match": manifestTag },
  });
  assert.equal(otherManifest.status, 200);
  assert.notEqual(otherManifest.headers.get("ETag"), manifestTag);
  const assets = [];
  async function verifyAsset(path, label, contentType) {
    const request = await call(path, { headers });
    assert.equal(request.status, 200, label);
    assert.equal(request.headers.get("Cache-Control"), "private, no-cache", label);
    if (contentType) assert.equal(request.headers.get("Content-Type"), contentType, label);
    const relative = path.replace(/^\/game\/(?:v\/[a-f0-9]{64}\/)?/, "");
    const file = createReadStream(join(playerDirectory, relative));
    // Some workerd bridges return an already decoded body.
    const header = request.headers.get("Content-Encoding");
    let expected = file;
    if (!header && relative.endsWith(".br")) expected = file.pipe(createBrotliDecompress());
    if (!header && relative.endsWith(".gz")) expected = file.pipe(createGunzip());
    const sha256 = await digest(request.body);
    assert.equal(sha256, await digest(expected), label);
    assets.push({ path, sha256, contentEncoding: header });
    console.log("PASS authenticated " + label + " matches its local build");
  }
  for (const key of ["loaderUrl", "dataUrl", "frameworkUrl", "codeUrl"]) await verifyAsset(manifest[key], key);
  const cinematics = await readdir(join(playerDirectory, "StreamingAssets", "Cinematics")).catch((error) => {
    if (error.code === "ENOENT") return [];
    throw error;
  });
  const videos = cinematics.filter((name) => name.endsWith(".webm")).sort();
  for (const name of videos) {
    const path = manifest.streamingAssetsUrl + "/Cinematics/" + name;
    assert.equal((await call(path, { method: "HEAD" })).status, 401, name);
    await verifyAsset(path, name, "video/webm");
  }
  const report = { invite: true, admin: true, play: true, presence: true, privateRevalidation: true,
    sessionIsolation: true, videos: videos.length, staged, assets };
  if (chrome) {
    report.browserLoadMilliseconds = await checkBrowser({
      chrome, output: join(work, reuse ? "chromium-retry" : "chromium"), workerOrigin: origin, dispatch: call,
      ...await createInvite("Validação Chromium"),
    });
  }
  await database.prepare("UPDATE invites SET revoked_at = unixepoch() WHERE token_hash = ?")
    .bind(await hash(playerInvite.invite)).run();
  assert.equal((await call("/game/build.json", {
    headers: { ...headers, "If-None-Match": manifestTag },
  })).status, 401);
  assert.equal((await call("/game/build.json", { method: "HEAD", headers: { Cookie: other } })).status, 200);
  report.revocation = true;
  await writeFile(join(work, "verification-report.json"), JSON.stringify(report, null, 2));
  console.log(JSON.stringify(report));
} finally {
  await runtime.dispose();
}
