import assert from "node:assert/strict";
import { once } from "node:events";
import { mkdir, writeFile } from "node:fs/promises";
import { createServer } from "node:http";
import { join } from "node:path";
import { pipeline } from "node:stream/promises";
import { setTimeout as wait } from "node:timers/promises";
import { capture, openChromium, processMemory } from "../../Campaign/chromium.mjs";

export async function relay(request, response, browserOrigin, workerOrigin, dispatch) {
  const local = new URL(request.url, browserOrigin);
  if (local.origin !== browserOrigin) return response.writeHead(400).end();
  const headers = new Headers(request.headers);
  headers.delete("host");
  headers.delete("connection");
  if (headers.get("Origin") === browserOrigin) headers.set("Origin", workerOrigin);
  const result = await dispatch(local.pathname + local.search, {
    method: request.method, headers, body: request.method === "POST" ? request : undefined, duplex: "half",
  });
  // dispatchFetch can decode the Brotli/gzip body while preserving the
  // FixedLengthStream's encoded length. HTTP must frame the decoded body.
  const decoded = /\.(?:br|gz)$/.test(local.pathname) && !result.headers.has("Content-Encoding");
  for (const [name, value] of result.headers) {
    if (name === "transfer-encoding" || name === "set-cookie" || (decoded && name === "content-length")) continue;
    response.setHeader(name, value);
  }
  const cookies = result.headers.getSetCookie();
  if (cookies.length) response.setHeader("Set-Cookie", cookies);
  response.writeHead(result.status);
  if (result.body) await pipeline(result.body, response);
  else response.end();
}

async function waitFor(cdp, expression, seconds, message) {
  const deadline = performance.now() + seconds * 1000;
  while (performance.now() < deadline) {
    const reply = await cdp.send("Runtime.evaluate", { expression, returnByValue: true }).catch(() => null);
    if (reply?.result.value) return;
    await wait(1000);
  }
  throw new Error(message);
}

export async function checkBrowser({ chrome, output, workerOrigin, dispatch, name, invite }) {
  await mkdir(output);
  const events = [];
  let chromium;
  let browserOrigin;
  const server = createServer((request, response) => {
    response.setTimeout(45000, () => response.destroy());
    relay(request, response, browserOrigin, workerOrigin, dispatch).catch(() => {
      if (response.headersSent) response.destroy();
      else response.writeHead(502).end();
    });
  });
  server.listen(0, "127.0.0.1");
  await once(server, "listening", { signal: AbortSignal.timeout(10000) });
  browserOrigin = "http://127.0.0.1:" + server.address().port;
  try {
    chromium = await openChromium(chrome, join(output, "Profile"), output, events);
    const { cdp, port } = chromium;
    await cdp.send("Page.navigate", { url: browserOrigin });
    await waitFor(cdp, `document.readyState === 'complete' && !!document.querySelector('#player-form')`, 30, "Portal login form did not load.");
    const form = await cdp.send("Runtime.evaluate", { expression: `(() => {
      document.querySelector('#name').value = ${JSON.stringify(name)};
      document.querySelector('#invite').value = ${JSON.stringify(invite)};
      document.querySelector('#player-form').requestSubmit();
    })()` });
    assert.equal(form.exceptionDetails, undefined, "Portal login could not be submitted.");
    await waitFor(cdp, `document.querySelector('#player')?.hidden === false && !document.querySelector('#play')?.disabled`, 30, "The authenticated portal did not enable play.");
    const started = performance.now();
    await cdp.send("Runtime.evaluate", { expression: `document.querySelector('#play').click()` });
    await waitFor(cdp, `location.pathname === '/play' && document.querySelector('#game-canvas')?.hidden === false &&
      document.querySelector('#progress')?.hidden === true && document.querySelector('#status')?.textContent === ''`,
    240, "The authenticated Unity canvas did not finish loading.");
    const report = { ready: true, loadMilliseconds: Math.round(performance.now() - started),
      processes: await processMemory(port).catch(() => []), events };
    await capture(cdp, join(output, "authenticated-player.png"));
    await writeFile(join(output, "browser-report.json"), JSON.stringify(report, null, 2));
    return report.loadMilliseconds;
  } catch (error) {
    await writeFile(join(output, "browser-failure.json"), JSON.stringify({ error: error.message, events }, null, 2));
    throw error;
  } finally {
    await chromium?.close();
    server.closeAllConnections();
    server.close();
  }
}
