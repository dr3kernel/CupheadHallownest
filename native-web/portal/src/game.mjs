import { hash } from "./identity.mjs";

export const GAME_ENTRY = "/game/build.json";
export const PRIVATE_GAME_CACHE = "private, no-cache";
// Leave room under the Workers Free subrequest limit for authentication and manifest lookups.
export const MAX_PARTS = 44;
export const PART_BYTES = 24 * 1024 * 1024;
const MAP_PATH = "/game/_media-map.json";

export function asset(env, url, path, method = "GET") {
  return env.ASSETS.fetch(new Request(new URL(path, url), { method, headers: { "Accept-Encoding": "identity" } }));
}

function gameHeaders(path, response) {
  const headers = new Headers(response?.headers);
  const encoding = /\.(br|gz)$/.exec(path)?.[1];
  const plain = encoding ? path.slice(0, -(encoding.length + 1)) : path;
  if (encoding) headers.set("Content-Encoding", encoding === "br" ? "br" : "gzip");
  if (plain.endsWith(".wasm")) headers.set("Content-Type", "application/wasm");
  else if (plain.endsWith(".webm")) headers.set("Content-Type", "video/webm");
  else if (plain.endsWith(".js")) headers.set("Content-Type", "text/javascript; charset=utf-8");
  else if (plain.endsWith(".data") || plain.endsWith(".unityweb"))
    headers.set("Content-Type", "application/octet-stream");
  if (!headers.has("Content-Type")) headers.set("Content-Type", "application/octet-stream");
  return headers;
}

export function validGamePath(path) {
  return path.startsWith("/game/") && path.length <= 240 &&
    path.slice(6).split("/").every((segment) => /^[a-zA-Z0-9][a-zA-Z0-9_.-]*$/.test(segment));
}

function mediaBody(env, url, parts) {
  let index = 0;
  let reader;
  let cancelled = false;
  return new ReadableStream({
    async pull(controller) {
      while (!cancelled) {
        if (!reader) {
          if (index === parts.length) { controller.close(); return; }
          const part = await asset(env, url, parts[index++]);
          if (cancelled) { await part.body?.cancel(); return; }
          if (!part.ok || !part.body) throw new Error("Missing Unity media part");
          reader = part.body.getReader();
        }
        const { value, done } = await reader.read();
        if (cancelled) return;
        if (!done) { controller.enqueue(value); return; }
        reader.releaseLock();
        reader = null;
      }
    },
    async cancel() {
      cancelled = true;
      await reader?.cancel();
    },
  });
}

export async function gameAsset(env, url, request, sessionHash) {
  const path = url.pathname;
  const method = request.method;
  async function validator(digest) {
    // A validator from another session must not select a cached response.
    const tag = '"' + await hash(sessionHash + ":" + digest) + '"';
    const headers = new Headers({ ETag: tag, Vary: "Cookie", "Cache-Control": PRIVATE_GAME_CACHE });
    const validators = request.headers.get("If-None-Match")?.split(",").map((value) => value.trim());
    const fresh = validators?.some((value) => value === "*" || value === tag || value === "W/" + tag);
    return { headers, fresh };
  }
  if (path === GAME_ENTRY) {
    const response = await asset(env, url, path);
    if (!response.ok) return new Response(null, { status: response.status });
    const manifest = await response.text();
    const { headers, fresh } = await validator(await hash(manifest));
    if (fresh) return new Response(null, { status: 304, headers });
    headers.set("Content-Type", "application/json; charset=utf-8");
    return new Response(method === "HEAD" ? null : manifest, { headers });
  }

  const route = /^\/game\/v\/([a-f0-9]{64})\/((?:Build|StreamingAssets)\/.+)$/.exec(path);
  if (!route) return new Response(null, { status: 404 });
  const [, version, relative] = route;
  const map = await asset(env, url, MAP_PATH);
  if (!map.ok) return new Response(null, { status: map.status });
  const index = await map.json();
  const entry = version === index.version && index.entries && Object.hasOwn(index.entries, relative)
    ? index.entries[relative] : null;
  if (!entry || !/^[a-f0-9]{64}$/.test(entry.sha256) || !Number.isSafeInteger(entry.size) ||
      entry.size <= 0 || entry.size > MAX_PARTS * PART_BYTES ||
      !Array.isArray(entry.parts) || entry.parts.length > MAX_PARTS ||
      !entry.parts.every((part) => /^_chunks\/[a-f0-9]{64}-\d+\.bin$/.test(part))) {
    return new Response(null, { status: 404 });
  }
  const { headers: cache, fresh } = await validator(version + ":" + entry.sha256);
  if (fresh) return new Response(null, { status: 304, headers: cache });

  const direct = entry.parts.length ? null : await asset(env, url, path, method);
  if (direct && !direct.ok) return direct;
  const headers = gameHeaders(path, direct);
  for (const [key, value] of cache) headers.set(key, value);
  if (direct) return new Response(direct.body, { status: direct.status, headers, encodeBody: "manual" });

  headers.set("Content-Length", String(entry.size));
  let body = method === "HEAD" ? null :
    mediaBody(env, url, entry.parts.map((part) => "/game/v/" + version + "/" + part));
  if (body && globalThis.FixedLengthStream) {
    const stream = new FixedLengthStream(entry.size);
    void body.pipeTo(stream.writable).catch(() => console.error("Horizon Unity asset transfer failed"));
    body = stream.readable;
  }
  return new Response(body, { headers, encodeBody: "manual" });
}
