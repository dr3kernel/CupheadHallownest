import { equalHash, hash, newToken, playerName, tokenPattern } from "./identity.mjs";
import * as db from "./db.mjs";
import { asset, GAME_ENTRY, gameAsset, PRIVATE_GAME_CACHE, validGamePath } from "./game.mjs";

const PLAYER = "__Host-horizon_player";
const ADMIN = "__Host-horizon_admin";
const MAX_BODY = 2048;
const publicFiles = new Map([
  ["/", "/index.html"], ["/portal.css", "/portal.css"], ["/portal.js", "/portal.js"],
  ["/session.js", "/session.js"], ["/admin.js", "/admin.js"], ["/play.js", "/play.js"],
]);
const api = new Map([
  ["/api/player/login", ["POST", playerLogin]],
  ["/api/player/session", ["GET", playerInfo]],
  ["/api/player/heartbeat", ["POST", playerHeartbeat]],
  ["/api/player/logout", ["POST", (ctx) => logout(ctx, false)]],
  ["/api/admin/login", ["POST", adminLogin]],
  ["/api/admin/players", ["GET", adminPlayers]],
  ["/api/admin/logout", ["POST", (ctx) => logout(ctx, true)]],
]);

function json(value, status = 200, headers) {
  return Response.json(value, { status, headers });
}

function redirect(path) {
  return new Response(null, { status: 303, headers: { Location: path } });
}

function cookie(name, value, age) {
  return `${name}=${value}; Max-Age=${age}; Path=/; Secure; HttpOnly; SameSite=Strict`;
}

function readCookie(request, name) {
  const cookies = request.headers.get("Cookie")?.split(";") ?? [];
  const value = cookies.find((part) => part.trimStart().startsWith(name + "="))?.trim().slice(name.length + 1);
  return value && tokenPattern.test(value) ? hash(value) : null;
}

async function payload(request) {
  if (request.headers.get("Content-Type")?.split(";")[0].trim().toLowerCase() !== "application/json" ||
      Number(request.headers.get("Content-Length")) > MAX_BODY || !request.body) return null;
  const reader = request.body.getReader();
  const bytes = new Uint8Array(MAX_BODY);
  let used = 0;
  while (true) {
    const { done, value } = await reader.read();
    if (done) break;
    if (used + value.length > MAX_BODY) { await reader.cancel(); return null; }
    bytes.set(value, used);
    used += value.length;
  }
  try {
    const data = JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(bytes.subarray(0, used)));
    return data && typeof data === "object" && !Array.isArray(data) ? data : null;
  } catch { return null; }
}

async function playerLogin({ request, env, now }) {
  const data = await payload(request);
  const name = playerName(data?.name);
  if (!name || typeof data.invite !== "string" || !tokenPattern.test(data.invite.trim()))
    return json({ error: "Confira o nome e o código de convite." }, 400);
  const token = newToken();
  const session = await db.loginPlayer(env.DB, {
    inviteHash: await hash(data.invite.trim()), nameKey: name.key, tokenHash: await hash(token), now,
  });
  if (!session) return json({ error: "Nome ou convite inválido ou expirado." }, 401);
  return json({ ok: true }, 200, { "Set-Cookie": cookie(PLAYER, token, session.expires_at - now) });
}

async function adminLogin({ request, env, now }) {
  if (!env.ADMIN_TOKEN || !tokenPattern.test(env.ADMIN_TOKEN)) return json({ error: "Acesso indisponível." }, 503);
  const data = await payload(request);
  const key = await hash(env.ADMIN_TOKEN);
  if (typeof data?.token !== "string" || !tokenPattern.test(data.token.trim()) ||
      !equalHash(await hash(data.token.trim()), key)) return json({ error: "Credencial inválida." }, 401);
  const token = newToken();
  await db.loginAdmin(env.DB, await hash(token), key, now);
  return json({ ok: true }, 200, { "Set-Cookie": cookie(ADMIN, token, db.ADMIN_TTL) });
}

async function currentPlayer({ request, env, now }) {
  const token = await readCookie(request, PLAYER);
  return token ? db.playerSession(env.DB, token, now) : null;
}

async function currentAdmin({ request, env, now }) {
  const token = await readCookie(request, ADMIN);
  return token && env.ADMIN_TOKEN && tokenPattern.test(env.ADMIN_TOKEN) ?
    db.adminSession(env.DB, token, await hash(env.ADMIN_TOKEN), now) : null;
}

const unauthorized = () => json({ error: "Entre novamente para continuar." }, 401);

async function playerInfo(ctx) {
  const player = await currentPlayer(ctx);
  if (!player) return unauthorized();
  const entry = await asset(ctx.env, ctx.url, GAME_ENTRY, "HEAD");
  return json({
    name: player.name, expiresAt: player.expires_at, buildReady: entry.ok, heartbeatSeconds: db.HEARTBEAT_INTERVAL,
  });
}

async function playerHeartbeat({ request, env, now }) {
  const token = await readCookie(request, PLAYER);
  if (!token || !await db.heartbeat(env.DB, token, now)) return unauthorized();
  return new Response(null, { status: 204 });
}

async function logout({ request, env }, admin) {
  const name = admin ? ADMIN : PLAYER;
  const token = await readCookie(request, name);
  if (token) await db.dropSession(env.DB, token, admin);
  return new Response(null, { status: 204, headers: { "Set-Cookie": cookie(name, "", 0) } });
}

async function adminPlayers(ctx) {
  if (!await currentAdmin(ctx)) return unauthorized();
  const { results } = await db.listPlayers(ctx.env.DB, ctx.now);
  return json({ players: results.map((row) => ({ name: row.name, online: Boolean(row.online), lastSeenAt: row.last_seen_at })) });
}

function secure(response, publicAsset = false, game = false) {
  const headers = new Headers(response.headers);
  const cache = game && headers.get("Cache-Control") === PRIVATE_GAME_CACHE &&
    (response.status === 200 || response.status === 304) ? PRIVATE_GAME_CACHE : "no-store";
  headers.set("Cache-Control", publicAsset && response.ok ? "public, max-age=300" : cache);
  headers.set("Strict-Transport-Security", "max-age=31536000");
  headers.set("X-Content-Type-Options", "nosniff");
  headers.set("X-Robots-Tag", "noindex, nofollow");
  headers.set("Referrer-Policy", "no-referrer");
  headers.set("Content-Security-Policy", [
    "default-src 'self'", "script-src 'self' 'wasm-unsafe-eval'", "style-src 'self' 'unsafe-inline'",
    "img-src 'self' blob: data:", "media-src 'self' blob:", "connect-src 'self'", "worker-src 'self' blob:",
    "object-src 'none'", "base-uri 'none'", "form-action 'self'", "frame-ancestors 'none'",
  ].join("; "));
  return new Response(response.body, { status: response.status, statusText: response.statusText, headers, encodeBody: "manual" });
}

async function route(ctx) {
  const { request, env, url } = ctx;
  const path = url.pathname;
  const method = request.method;
  if (api.has(path)) {
    const [allowed, handler] = api.get(path);
    if (method !== allowed) return json({ error: "Método não permitido." }, 405, { Allow: allowed });
    if (method === "POST" && request.headers.get("Origin") !== url.origin)
      return json({ error: "Origem não permitida." }, 403);
    const login = path.endsWith("/login");
    const limit = login ? env.LOGIN_LIMIT : env.API_LIMIT;
    const ip = request.headers.get("CF-Connecting-IP") || "local";
    const scope = login ? (path === "/api/admin/login" ? "admin:" : "player:") : "api:";
    if (!(await limit.limit({ key: scope + ip })).success)
      return json({ error: "Muitas tentativas. Aguarde um minuto." }, 429, { "Retry-After": "60" });
    return handler(ctx);
  }
  if (method !== "GET" && method !== "HEAD") return new Response(null, { status: 405, headers: { Allow: "GET, HEAD" } });
  if (publicFiles.has(path)) return asset(env, url, publicFiles.get(path), method);
  if (path === "/admin/login") return asset(env, url, "/private/admin-login.html", method);
  if (path === "/admin") return await currentAdmin(ctx) ?
    asset(env, url, "/private/admin.html", method) : redirect("/admin/login");
  if (path === "/play") return await currentPlayer(ctx) ?
    asset(env, url, "/private/play.html", method) : redirect("/");
  if (validGamePath(path)) {
    const sessionHash = await readCookie(request, PLAYER);
    if (!sessionHash || !await db.playerSession(env.DB, sessionHash, ctx.now)) return unauthorized();
    return gameAsset(env, url, request, sessionHash);
  }
  return new Response("Página não encontrada.", { status: 404 });
}

export function createWorker(clock = () => Math.floor(Date.now() / 1000)) {
  return {
    async fetch(request, env) {
      const url = new URL(request.url);
      if (url.protocol !== "https:") {
        url.protocol = "https:";
        return Response.redirect(url.toString(), 308);
      }
      try {
        const response = await route({ request, env, url, now: clock() });
        return secure(response, publicFiles.has(url.pathname) && url.pathname !== "/", validGamePath(url.pathname));
      } catch (error) {
        console.error("Horizon request failed", error?.name ?? "Error");
        return secure(json({ error: "Serviço temporariamente indisponível." }, 503));
      }
    },
  };
}

export default createWorker();
