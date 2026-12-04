import { createHash } from "node:crypto";
import { createReadStream, createWriteStream } from "node:fs";
import { mkdir, readFile, readdir, stat, writeFile } from "node:fs/promises";
import { createServer } from "node:http";
import { once } from "node:events";
import { execFile, spawn } from "node:child_process";
import { dirname, extname, join, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { setTimeout as wait } from "node:timers/promises";
import { promisify } from "node:util";

const mime = {
  ".html": "text/html", ".js": "text/javascript", ".wasm": "application/wasm",
  ".css": "text/css", ".png": "image/png", ".webm": "video/webm", ".json": "application/json",
};

async function debugPort(profile) {
  const value = await readFile(join(profile, "DevToolsActivePort"), "utf8").catch(() => "");
  return Number(value.split(/\r?\n/)[0]);
}

async function readyPort(profile, browser, previousPort) {
  for (let i = 0; i < 120 && browser.exitCode === null; i++) {
    const port = await debugPort(profile);
    if (port > 0 && port !== previousPort) return port;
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

async function playerRevision(player) {
  const build = join(player, "Build");
  const names = (await readdir(build)).sort();
  const wasm = names.find((name) => name.endsWith(".wasm"));
  if (!wasm) throw new Error("Expected an uncompressed Unity WebAssembly player.");
  const hash = createHash("sha256");
  for await (const chunk of createReadStream(join(build, wasm))) hash.update(chunk);
  const wasmSha256 = hash.digest("hex");
  const timestamps = await Promise.all(names.map(async (name) => (await stat(join(build, name))).mtimeMs));
  const version = createHash("sha256").update(JSON.stringify([wasmSha256, names, timestamps])).digest("hex").slice(0, 16);
  return { version, wasmSha256 };
}

async function serve(player, version, response, request) {
  const path = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
  const file = resolve(player, "." + (path === "/" ? "/index.html" : path));
  if (!file.startsWith(player + sep)) {
    response.writeHead(404).end();
    return;
  }
  if (file === join(player, "index.html")) {
    const html = await readFile(file, "utf8");
    const instrumented = html.replace(/\.then\(\s*\(unityInstance\)\s*=>\s*\{/, "$& window.horizonUnity = unityInstance;")
      .replace(/buildUrl\s*\+\s*"\/[^"]+"/g, (url) => url.slice(0, -1) + "?build=" + version + '"');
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

export async function capture(cdp, file) {
  const png = await cdp.send("Page.captureScreenshot", { format: "png" });
  await writeFile(file, Buffer.from(png.data, "base64"));
}

export async function processMemory(port) {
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
      " | Select-Object Id,WorkingSet64,PeakWorkingSet64,PrivateMemorySize64 | ConvertTo-Json -Compress"], { windowsHide: true });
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

async function waitForPlayer(cdp, seconds, previousTimeOrigin = 0) {
  for (let i = 0; i < seconds; i++) {
    const initialized = await cdp.send("Runtime.evaluate", {
      expression: "Boolean(window.horizonUnity) && performance.timeOrigin !== " + JSON.stringify(previousTimeOrigin),
      returnByValue: true,
    }).catch(() => null);
    if (initialized?.result.value) return;
    await wait(1000);
  }
  throw new Error("The Unity player did not initialize in Chromium.");
}

function isSceneName(name) {
  return typeof name === "string" && /^\w+$/.test(name);
}

async function expectScenes(events, eventIndex, names, seconds) {
  if (!Array.isArray(names) || names.length === 0 || !names.every(isSceneName)) {
    throw new Error("Expected a non-empty list of Unity scene names.");
  }
  const matches = names.map((name) => "HORIZON_SCENE_LOADED=" + name + " mode=");
  let expectedIndex = 0;
  for (let i = 0; i <= seconds; i++) {
    while (eventIndex < events.length) {
      if (events[eventIndex++].text?.startsWith(matches[expectedIndex])) {
        expectedIndex++;
        if (expectedIndex === names.length) return;
      }
    }
    if (i < seconds) await wait(1000);
  }
  throw new Error("Chromium did not load the expected scene " + names[expectedIndex] + ".");
}

async function browserProfile(output, previousReport) {
  if (!previousReport) return { directory: join(output, "Profile"), port: 0 };
  const report = JSON.parse(await readFile(previousReport, "utf8"));
  const base = new URL(report.origin ?? report.events.find(({ kind, url }) => kind === "http" && url)?.url);
  if (base.protocol !== "http:" || base.hostname !== "127.0.0.1" || !base.port || !report.state.ready)
    throw new Error("Expected a previous report from the isolated Chromium harness.");
  const directory = resolve(report.profileDirectory ?? join(dirname(previousReport), "Profile"));
  if (!(await stat(directory)).isDirectory()) throw new Error("The previous browser profile is missing.");
  return { directory, port: Number(base.port) };
}

export async function openChromium(chrome, directory, output, events) {
  const oldPort = await debugPort(directory);
  const browser = spawn(chrome, ["--headless", "--remote-debugging-port=0", "--user-data-dir=" + directory,
    "--no-first-run", "--no-default-browser-check", "--disable-background-networking",
    "--window-size=1280,800", "about:blank"], { windowsHide: true });
  browser.stderr.pipe(createWriteStream(join(output, "chromium.log"), { flags: "wx" }));
  let cdp;
  async function close() {
    if (cdp && browser.exitCode === null) {
      const exiting = once(browser, "exit");
      void cdp.send("Browser.close").catch(() => {});
      await Promise.race([exiting, wait(5000)]);
    }
    if (cdp) cdp.socket.close();
    if (browser.exitCode === null) browser.kill();
  }
  try {
    await once(browser, "spawn");
    const port = await readyPort(directory, browser, oldPort);
    const targets = await fetch("http://127.0.0.1:" + port + "/json/list").then((response) => response.json());
    cdp = connect(targets.find(({ type }) => type === "page").webSocketDebuggerUrl, (event) => recordEvent(events, event));
    await once(cdp.socket, "open");
    await Promise.all(["Page.enable", "Runtime.enable", "Network.enable", "Performance.enable"].map((method) => cdp.send(method)));
    return { cdp, port, close };
  } catch (error) {
    await close();
    throw error;
  }
}

async function run(chrome, player, output, steps, seconds, previousReport) {
  const profile = await browserProfile(output, previousReport);
  const revision = await playerRevision(player);
  await mkdir(output);
  const server = createServer((request, response) => {
    serve(player, revision.version, response, request).catch(() => {
      if (response.headersSent) response.destroy();
      else response.writeHead(404).end();
    });
  });
  server.listen(profile.port, "127.0.0.1");
  await once(server, "listening");
  const url = "http://127.0.0.1:" + server.address().port;
  const events = [];
  let chromium;
  try {
    chromium = await openChromium(chrome, profile.directory, output, events);
    const { cdp, port } = chromium;
    await cdp.send("Page.navigate", { url });
    await waitForPlayer(cdp, seconds);
    await capture(cdp, join(output, "startup.png"));
    let firstSceneEvent = 0;
    const followed = new Set();
    for (const step of steps) {
      if (step.reload) {
        const { result } = await cdp.send("Runtime.evaluate", { expression: "performance.timeOrigin", returnByValue: true });
        firstSceneEvent = events.length;
        await cdp.send("Page.navigate", { url });
        await waitForPlayer(cdp, seconds, result.value);
      } else if (step.diagnosticScene) {
        if (!isSceneName(step.diagnosticScene)) throw new Error("Invalid diagnostic scene name.");
        const firstDiagnosticEvent = events.length;
        const { exceptionDetails } = await cdp.send("Runtime.evaluate", {
          expression: 'window.horizonUnity.SendMessage("_GameManager", "LoadScene", ' + JSON.stringify(step.diagnosticScene) + ")",
        });
        if (exceptionDetails) throw new Error("Unity rejected diagnostic scene " + step.diagnosticScene + ".");
        await expectScenes(events, firstDiagnosticEvent, [step.diagnosticScene], step.seconds ?? 60);
      } else if (step.key || step.keys) {
        const keys = (step.keys ?? [step]).map(({ key, code, vk }) => ({ key, code: code ?? key, windowsVirtualKeyCode: vk }));
        for (const key of keys) await cdp.send("Input.dispatchKeyEvent", { type: "keyDown", ...key });
        await wait(step.hold ?? 25);
        if (Number.isSafeInteger(step.captureHeld)) await capture(cdp, join(output, String(step.captureHeld) + ".png"));
        for (const key of keys.reverse()) await cdp.send("Input.dispatchKeyEvent", { type: "keyUp", ...key });
      } else if (step.click) {
        const [x, y] = step.click;
        await cdp.send("Input.dispatchMouseEvent", { type: "mouseMoved", x, y });
        const pointer = { x, y, button: "left", clickCount: 1 };
        await cdp.send("Input.dispatchMouseEvent", { type: "mousePressed", ...pointer });
        await wait(step.hold ?? 80);
        await cdp.send("Input.dispatchMouseEvent", { type: "mouseReleased", ...pointer });
      }
      await wait(step.wait ?? 0);
      if (step.expectScenes) await expectScenes(events, firstSceneEvent, step.expectScenes, step.seconds ?? 60);
      if (Number.isSafeInteger(step.capture)) await capture(cdp, join(output, String(step.capture) + ".png"));
      if (step.follow) {
        if (followed.has(step.follow)) throw new Error("Repeated Chromium continuation " + step.follow + ".");
        followed.add(step.follow);
        steps.push(...await followSteps(output, step.follow, step.seconds ?? 120));
      }
    }
    const evaluation = await cdp.send("Runtime.evaluate", {
      expression: "({ ready: Boolean(window.horizonUnity), wasmHeapBytes: window.horizonUnity?.Module?.HEAPU8?.byteLength ?? null, canvas: [document.querySelector('canvas')?.width,document.querySelector('canvas')?.height] })",
      returnByValue: true,
    });
    const metrics = await cdp.send("Performance.getMetrics");
    const processes = await processMemory(port).catch(() => []);
    const state = evaluation.result.value;
    const report = { origin: url, profileDirectory: profile.directory, revision, state, metrics: metrics.metrics, processes, steps, events };
    await writeFile(join(output, "browser-report.json"), JSON.stringify(report, null, 2));
    console.log(JSON.stringify({ state, scenes: events.filter(({ text }) => text?.startsWith("HORIZON_SCENE_LOADED=")) }));
    if (!state.ready) process.exitCode = 1;
  } catch (error) {
    await writeFile(join(output, "browser-failure.json"), JSON.stringify({ origin: url, error: error.message, steps, events }, null, 2));
    throw error;
  } finally {
    await chromium?.close();
    server.closeAllConnections();
    server.close();
  }
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const [chromePath, playerPath, outputPath, stepsPath, startupSeconds, previousReport] = process.argv.slice(2);
  if (!chromePath || !playerPath || !outputPath) throw new Error("Usage: chromium.mjs <chrome> <player> <new-output> [steps.json] [startup-seconds] [previous-report.json]");
  const steps = stepsPath ? JSON.parse(await readFile(stepsPath, "utf8")) : [];
  await run(resolve(chromePath), resolve(playerPath), resolve(outputPath), steps, Number(startupSeconds ?? 180), previousReport);
}
