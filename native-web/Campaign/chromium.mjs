import { createReadStream } from "node:fs";
import { mkdir, readFile, stat, writeFile } from "node:fs/promises";
import { createServer } from "node:http";
import { once } from "node:events";
import { execFile, spawn } from "node:child_process";
import { extname, join, resolve, sep } from "node:path";
import { setTimeout as wait } from "node:timers/promises";
import { promisify } from "node:util";

const mime = {
  ".html": "text/html", ".js": "text/javascript", ".wasm": "application/wasm",
  ".css": "text/css", ".png": "image/png", ".webm": "video/webm", ".json": "application/json",
};

async function readyPort(profile, browser) {
  for (let i = 0; i < 120 && browser.exitCode === null; i++) {
    const value = await readFile(join(profile, "DevToolsActivePort"), "utf8").catch(() => "");
    const port = Number(value.split(/\r?\n/)[0]);
    if (port > 0) return port;
    await wait(250);
  }
  throw new Error("Chromium did not open its isolated DevTools endpoint.");
}

function connect(url, onEvent) {
  const socket = new WebSocket(url);
  let nextId = 0;
  const inflight = new Map();
  socket.addEventListener("message", ({ data }) => {
    const message = JSON.parse(data);
    if (!message.id) return onEvent(message);
    const pending = inflight.get(message.id);
    if (!pending) return;
    inflight.delete(message.id);
    if (message.error) pending.reject(new Error(message.error.message));
    else pending.resolve(message.result);
  });
  socket.addEventListener("close", () => {
    for (const pending of inflight.values()) pending.reject(new Error("Chromium CDP closed."));
    inflight.clear();
  });
  socket.addEventListener("error", () => {
    for (const pending of inflight.values()) pending.reject(new Error("Chromium CDP error."));
  });
  return {
    socket,
    send(method, params = {}) {
      const id = ++nextId;
      socket.send(JSON.stringify({ id, method, params }));
      return new Promise((resolve, reject) => inflight.set(id, { resolve, reject }));
    },
  };
}

async function serve(player, response, request) {
  const path = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
  const file = resolve(player, "." + (path === "/" ? "/index.html" : path));
  if (!file.startsWith(player + sep)) {
    response.writeHead(404).end();
    return;
  }
  if (file === join(player, "index.html")) {
    const html = await readFile(file, "utf8");
    const instrumented = html.replace(/\.then\(\s*\(unityInstance\)\s*=>\s*\{/, "$& window.horizonUnity = unityInstance;");
    response.writeHead(200, { "Content-Type": "text/html" }).end(instrumented);
    return;
  }
  const state = await stat(file);
  if (!state.isFile()) {
    response.writeHead(404).end();
    return;
  }
  response.setHeader("Content-Length", state.size);
  response.setHeader("Content-Type", mime[extname(file)] ?? "application/octet-stream");
  if (request.method === "HEAD") response.end();
  else {
    const source = createReadStream(file);
    response.on("close", () => source.destroy());
    source.on("error", () => response.destroy());
    source.pipe(response);
  }
}

function recordEvent(events, { method, params }) {
  if (method === "Runtime.consoleAPICalled") {
    events.push({ kind: params.type, text: params.args.map((arg) => arg.value ?? arg.description ?? "").join(" ").slice(0, 1500) });
  } else if (method === "Runtime.exceptionThrown") {
    events.push({ kind: "exception", text: params.exceptionDetails.exception?.description ?? params.exceptionDetails.text });
  } else if (method === "Network.responseReceived") {
    const { url, status } = params.response;
    if (/127\.0\.0\.1/.test(url)) events.push({ kind: "http", url, status });
  } else if (method === "Network.loadingFailed") {
    events.push({ kind: "network", text: params.errorText });
  }
}

async function capture(cdp, file) {
  const png = await cdp.send("Page.captureScreenshot", { format: "png" });
  await writeFile(file, Buffer.from(png.data, "base64"));
}

async function processMemory(port) {
  if (process.platform !== "win32") return [];
  const browserUrl = await fetch("http://127.0.0.1:" + port + "/json/version")
    .then((result) => result.json());
  const browser = connect(browserUrl.webSocketDebuggerUrl, () => {});
  try {
    await once(browser.socket, "open");
    const { processInfo } = await browser.send("SystemInfo.getProcessInfo");
    const processIds = processInfo.map(({ id }) => id).filter(Number.isSafeInteger);
    if (!processIds.length) return [];
    const { stdout } = await promisify(execFile)("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command",
      "Get-Process -ErrorAction SilentlyContinue -Id " + processIds.join(",") +
      " | Select-Object Id,WorkingSet64,PrivateMemorySize64 | ConvertTo-Json -Compress"], { windowsHide: true });
    const samples = JSON.parse(stdout);
    return [samples].flat().map((sample) => ({ ...sample, role: processInfo.find(({ id }) => id === sample.Id)?.type }));
  } finally {
    browser.socket.close();
  }
}

async function followSteps(output, filename, seconds) {
  if (!/^[a-z0-9-]+\.json$/.test(filename)) throw new Error("Invalid continuation filename.");
  for (let i = 0; i < seconds; i++) {
    const json = await readFile(join(output, filename), "utf8").catch((error) => {
      if (error.code !== "ENOENT") throw error;
      return "";
    });
    if (json) {
      const steps = JSON.parse(json);
      if (!Array.isArray(steps)) throw new Error("Expected a continuation step array.");
      return steps;
    }
    await wait(1000);
  }
  return [];
}

async function run(chrome, player, output, steps, seconds) {
  await mkdir(output);
  const profile = join(output, "Profile");
  const server = createServer((request, response) => {
    serve(player, response, request).catch(() => {
      if (response.headersSent) response.destroy();
      else response.writeHead(404).end();
    });
  });
  server.listen(0, "127.0.0.1");
  await once(server, "listening");
  const url = "http://127.0.0.1:" + server.address().port;
  const browser = spawn(chrome, ["--headless", "--remote-debugging-port=0", "--user-data-dir=" + profile,
    "--no-first-run", "--no-default-browser-check", "--disable-background-networking",
    "--window-size=1280,800", "about:blank"], { windowsHide: true });
  const events = [];
  let cdp;
  try {
    const port = await readyPort(profile, browser);
    const targets = await fetch("http://127.0.0.1:" + port + "/json/list").then((response) => response.json());
    cdp = connect(targets.find(({ type }) => type === "page").webSocketDebuggerUrl, (event) => recordEvent(events, event));
    await once(cdp.socket, "open");
    await Promise.all(["Page.enable", "Runtime.enable", "Network.enable", "Performance.enable"].map((method) => cdp.send(method)));
    await cdp.send("Page.navigate", { url });
    for (let i = 0; i < seconds; i++) {
      const initialized = await cdp.send("Runtime.evaluate", { expression: "Boolean(window.horizonUnity)", returnByValue: true });
      if (initialized.result.value) break;
      await wait(1000);
    }
    await capture(cdp, join(output, "startup.png"));
    for (const step of steps) {
      if (step.key) {
        const key = { key: step.key, code: step.code ?? step.key, windowsVirtualKeyCode: step.vk };
        await cdp.send("Input.dispatchKeyEvent", { type: "keyDown", ...key });
        await wait(step.hold ?? 25);
        await cdp.send("Input.dispatchKeyEvent", { type: "keyUp", ...key });
      } else if (step.click) {
        const [x, y] = step.click;
        await cdp.send("Input.dispatchMouseEvent", { type: "mouseMoved", x, y });
        const pointer = { x, y, button: "left", clickCount: 1 };
        await cdp.send("Input.dispatchMouseEvent", { type: "mousePressed", ...pointer });
        await wait(step.hold ?? 80);
        await cdp.send("Input.dispatchMouseEvent", { type: "mouseReleased", ...pointer });
      }
      await wait(step.wait ?? 0);
      if (Number.isSafeInteger(step.capture)) await capture(cdp, join(output, String(step.capture) + ".png"));
      if (step.follow) steps.push(...await followSteps(output, step.follow, step.seconds ?? 120));
    }
    const evaluation = await cdp.send("Runtime.evaluate", {
      expression: "({ ready: Boolean(window.horizonUnity), wasmHeapBytes: window.horizonUnity?.Module?.HEAPU8?.byteLength ?? null, canvas: [document.querySelector('canvas')?.width,document.querySelector('canvas')?.height] })",
      returnByValue: true,
    });
    const metrics = await cdp.send("Performance.getMetrics");
    const processes = await processMemory(port).catch(() => []);
    const state = evaluation.result.value;
    await writeFile(join(output, "browser-report.json"), JSON.stringify({ state, metrics: metrics.metrics, processes, events }, null, 2));
    console.log(JSON.stringify({ state, scenes: events.filter(({ text }) => text?.startsWith("HORIZON_SCENE_LOADED=")) }));
    if (!state.ready) process.exitCode = 1;
  } finally {
    if (cdp) cdp.socket.close();
    if (browser.exitCode === null) browser.kill();
    server.closeAllConnections();
    server.close();
  }
}

const [chromePath, playerPath, outputPath, stepsPath, startupSeconds] = process.argv.slice(2);
if (!chromePath || !playerPath || !outputPath) throw new Error("Usage: chromium.mjs <chrome> <player> <new-output> [steps.json] [startup-seconds]");
const steps = stepsPath ? JSON.parse(await readFile(stepsPath, "utf8")) : [];
await run(resolve(chromePath), resolve(playerPath), resolve(outputPath), steps, Number(startupSeconds ?? 180));
