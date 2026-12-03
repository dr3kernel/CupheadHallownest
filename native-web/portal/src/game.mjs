export const GAME_ENTRY = "/game/build.json";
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

export async function gameAsset(env, url, path, method) {
  const response = await asset(env, url, path, method);
  if (response.ok) return new Response(response.body, {
    status: response.status, headers: gameHeaders(path, response), encodeBody: "manual",
  });
  if (response.status !== 404 || path === GAME_ENTRY) return response;
  const map = await asset(env, url, MAP_PATH);
  if (!map.ok) return response;
  const entries = await map.json();
  const entry = Object.hasOwn(entries, path) ? entries[path] : null;
  if (!entry || !Number.isSafeInteger(entry.size) || entry.size <= 0 || entry.size > MAX_PARTS * PART_BYTES ||
      !Array.isArray(entry.parts) ||
      entry.parts.length === 0 || entry.parts.length > MAX_PARTS ||
      !entry.parts.every((part) => /^\/game\/_chunks\/[a-f0-9]{64}-\d+\.bin$/.test(part))) return response;
  const headers = gameHeaders(path);
  headers.set("Content-Length", String(entry.size));
  let body = method === "HEAD" ? null : mediaBody(env, url, entry.parts);
  if (body && globalThis.FixedLengthStream) {
    const stream = new FixedLengthStream(entry.size);
    void body.pipeTo(stream.writable).catch(() => console.error("Horizon Unity asset transfer failed"));
    body = stream.readable;
  }
  return new Response(body, { headers, encodeBody: "manual" });
}
