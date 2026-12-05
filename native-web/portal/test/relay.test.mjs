import assert from "node:assert/strict";
import { once } from "node:events";
import { createServer, get } from "node:http";
import { brotliCompressSync } from "node:zlib";
import test from "node:test";
import { relay } from "../tools/check-browser.mjs";

test("the local relay preserves encoded framing and omits stale length after decoding", async (t) => {
  const body = Buffer.from("unity data ".repeat(90));
  const encoded = brotliCompressSync(body);
  let origin;
  const server = createServer((request, response) => {
    relay(request, response, origin, "https://horizon.test", async (path) => {
      const compressed = path.endsWith("/encoded.data.br");
      const headers = { "Content-Length": String(encoded.length) };
      if (compressed) headers["Content-Encoding"] = "br";
      return new Response(compressed ? encoded : body, { headers });
    }).catch(() => response.destroy());
  });
  t.after(() => {
    server.closeAllConnections();
    server.close();
  });
  server.listen(0, "127.0.0.1");
  await once(server, "listening", { signal: AbortSignal.timeout(5000) });
  origin = "http://127.0.0.1:" + server.address().port;

  async function fetchRaw(path) {
    const response = await new Promise((resolve, reject) => {
      get(origin + path, { signal: AbortSignal.timeout(5000) }, resolve).once("error", reject);
    });
    const parts = [];
    for await (const part of response) parts.push(part);
    return { headers: response.headers, body: Buffer.concat(parts) };
  }
  const decoded = await fetchRaw("/game/decoded.data.br");
  assert.equal(decoded.headers["content-length"], undefined);
  assert.deepEqual(decoded.body, body);

  const compressed = await fetchRaw("/game/encoded.data.br");
  assert.equal(compressed.headers["content-length"], String(encoded.length));
  assert.equal(compressed.headers["content-encoding"], "br");
  assert.deepEqual(compressed.body, encoded);
});
