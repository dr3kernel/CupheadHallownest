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
    clearTimeout(pending.timer);
    if (message.error) pending.reject(new Error(message.error.message));
    else pending.resolve(message.result);
  });
  socket.addEventListener("close", () => {
    for (const pending of inflight.values()) {
      clearTimeout(pending.timer);
      pending.reject(new Error("Chromium CDP closed."));
    }
    inflight.clear();
  });
  socket.addEventListener("error", () => {
    for (const pending of inflight.values()) {
      clearTimeout(pending.timer);
      pending.reject(new Error("Chromium CDP error."));
    }
  });
  return {
    socket,
    send(method, params = {}) {
      const id = ++nextId;
      socket.send(JSON.stringify({ id, method, params }));
      return new Promise((resolve, reject) => {
        const timer = setTimeout(() => {
          inflight.delete(id);
          reject(new Error("Chromium CDP timed out: " + method));
        }, 15000);
        inflight.set(id, { resolve, reject, timer });
      });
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
  const browserUrl = await fetch("http://127.0.0.1:" + port + "/json/version", { signal: AbortSignal.timeout(10000) })
    .then((result) => result.json());
  const browser = connect(browserUrl.webSocketDebuggerUrl, () => {});
  try {
    await once(browser.socket, "open", { signal: AbortSignal.timeout(10000) });
    const { processInfo } = await browser.send("SystemInfo.getProcessInfo");
    const processIds = processInfo.map(({ id }) => id).filter(Number.isSafeInteger);
    if (!processIds.length) return [];
    const { stdout } = await promisify(execFile)("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command",
      "Get-Process -ErrorAction SilentlyContinue -Id " + processIds.join(",") +
      " | Select-Object Id,WorkingSet64,PeakWorkingSet64,PrivateMemorySize64 | ConvertTo-Json -Compress"],
    { windowsHide: true, timeout: 10000 });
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
  const deadline = performance.now() + seconds * 1000;
  while (performance.now() < deadline) {
    const initialized = await cdp.send("Runtime.evaluate", {
      expression: "Boolean(window.horizonUnity) && performance.timeOrigin !== " + JSON.stringify(previousTimeOrigin),
      returnByValue: true,
    }).catch(() => null);
    if (initialized?.result.value) return;
    await wait(1000);
  }
  throw new Error("The Unity player did not initialize in Chromium.");
}

async function sampleWebGLFrames(cdp, milliseconds) {
  const { result, exceptionDetails } = await cdp.send("Runtime.evaluate", {
    expression: '(' + (async (duration) => {
      const api = WebGL2RenderingContext.prototype;
      const names = ["drawArrays", "drawElements", "drawArraysInstanced", "drawElementsInstanced"];
      const originals = new Map();
      const target = document.querySelector("canvas");
      let drew = false;
      let drawnFrames = 0;
      const start = performance.now();
      try {
        for (const name of names) {
          const method = api[name];
          originals.set(name, method);
          api[name] = function (...args) {
            if (this.canvas === target) drew = true;
            return method.apply(this, args);
          };
        }
        await new Promise((resolve) => {
          function sample(now) {
            if (drew) drawnFrames++;
            drew = false;
            if (now - start >= duration) resolve();
            else requestAnimationFrame(sample);
          }
          requestAnimationFrame(sample);
        });
      } finally {
        for (const [name, method] of originals) api[name] = method;
      }
      const elapsedMilliseconds = Math.round(performance.now() - start);
      return { drawnFrames, elapsedMilliseconds, fps: drawnFrames * 1000 / elapsedMilliseconds };
    }).toString() + ')(' + milliseconds + ')',
    awaitPromise: true,
    returnByValue: true,
  });
  if (exceptionDetails || !result.value?.drawnFrames) throw new Error("No WebGL2 frames observed during sample.");
  return result.value;
}

async function evaluateHarness(cdp, fn, value) {
  const { result, exceptionDetails } = await cdp.send("Runtime.evaluate", {
    expression: "(" + fn.toString() + ")(" + JSON.stringify(value) + ")",
    awaitPromise: true,
    returnByValue: true,
  });
  if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
  return result.value;
}

async function saveSnapshot(slot) {
  const databases = await indexedDB.databases();
  const request = (operation) => new Promise((resolve, reject) => {
    operation.onsuccess = () => resolve(operation.result);
    operation.onerror = () => reject(operation.error);
  });
  for (const { name } of databases.filter((item) => item.name?.startsWith("/idbfs"))) {
    const db = await request(indexedDB.open(name));
    try {
      if (!db.objectStoreNames.contains("FILE_DATA")) continue;
      const store = db.transaction("FILE_DATA").objectStore("FILE_DATA");
      const keys = await request(store.getAllKeys());
      const key = keys.find((entry) => String(entry).endsWith("/" + slot));
      if (!key) continue;
      const row = await request(db.transaction("FILE_DATA").objectStore("FILE_DATA").get(key));
      if (!row?.contents) continue;
      const hash = await crypto.subtle.digest("SHA-256", row.contents);
      return { bytes: row.contents.byteLength, sha256: Array.from(new Uint8Array(hash),
        (value) => value.toString(16).padStart(2, "0")).join("") };
    } finally {
      db.close();
    }
  }
  return null;
}

function armSaveFault({ slot, mode }) {
  const proto = IDBObjectStore.prototype;
  if (window.horizonSaveFault?.armed) throw new Error("Another save fault is already armed.");
  const state = { armed: true, seen: false, slot, mode };
  window.horizonSaveFault = state;
  const original = proto.put;
  proto.put = function (...args) {
    if (this.name !== "FILE_DATA" || !String(args[1]).endsWith("/" + slot))
      return original.apply(this, args);
    proto.put = original;
    state.armed = false;
    state.seen = true;
    if (mode === "write") throw new DOMException("Horizon test write failure", "QuotaExceededError");
    const request = original.apply(this, args);
    request.addEventListener("success", () => this.transaction.abort(), { once: true });
    return request;
  };
  return state.armed;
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
    await once(browser, "spawn", { signal: AbortSignal.timeout(10000) });
    const port = await readyPort(directory, browser, oldPort);
    const targets = await fetch("http://127.0.0.1:" + port + "/json/list", { signal: AbortSignal.timeout(10000) })
      .then((response) => response.json());
    cdp = connect(targets.find(({ type }) => type === "page").webSocketDebuggerUrl, (event) => recordEvent(events, event));
    await once(cdp.socket, "open", { signal: AbortSignal.timeout(10000) });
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
    response.setTimeout(45000, () => response.destroy());
    serve(player, revision.version, response, request).catch(() => {
      if (response.headersSent) response.destroy();
      else response.writeHead(404).end();
    });
  });
  server.listen(profile.port, "127.0.0.1");
  await once(server, "listening", { signal: AbortSignal.timeout(10000) });
  const url = "http://127.0.0.1:" + server.address().port;
  const events = [];
  const frameSamples = [];
  const saveSamples = [];
  let chromium;
  try {
    chromium = await openChromium(chrome, profile.directory, output, events);
    const { cdp, port } = chromium;
    const started = performance.now();
    await cdp.send("Page.navigate", { url });
    await waitForPlayer(cdp, seconds);
    const loadMilliseconds = Math.round(performance.now() - started);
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
      } else if (step.diagnosticSave) {
        await evaluateHarness(cdp, () => {
          window.horizonUnity.SendMessage("_GameManager", "SaveGame");
        }, null);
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
      if (step.sampleFrames) {
        if (!Number.isSafeInteger(step.sampleFrames) || step.sampleFrames < 1000 || step.sampleFrames > 10000)
          throw new Error("Expected a WebGL2 frame sample between 1 and 10 seconds.");
        const scene = events.findLast(({ text }) => text?.startsWith("HORIZON_SCENE_LOADED="))?.text;
        frameSamples.push({ scene, ...await sampleWebGLFrames(cdp, step.sampleFrames) });
      }
      if (step.armSaveFault) {
        const { slot, mode } = step.armSaveFault;
        if (!/^user[1-4]\.dat$/.test(slot) || !["write", "abort"].includes(mode))
          throw new Error("Expected a disposable save slot and a write or abort fault.");
        await evaluateHarness(cdp, armSaveFault, { slot, mode });
      }
      if (step.saveSnapshot) {
        const { slot, label, expectUnchangedFrom, expectFault } = step.saveSnapshot;
        if (!/^user[1-4]\.dat$/.test(slot) || typeof label !== "string")
          throw new Error("Expected a disposable save slot and a snapshot label.");
        const saved = await evaluateHarness(cdp, saveSnapshot, slot);
        const fault = await evaluateHarness(cdp, () => window.horizonSaveFault ?? null, null);
        saveSamples.push({ slot, label, saved, fault });
        if (!saved) throw new Error("No persisted save observed: " + label);
        if (expectFault && fault?.seen !== true) throw new Error("Expected save fault did not fire: " + label);
        if (expectUnchangedFrom) {
          const before = saveSamples.find((sample) => sample.label === expectUnchangedFrom);
          if (!before?.saved || before.saved.sha256 !== saved?.sha256)
            throw new Error("Persisted save changed after the injected failure: " + label);
        }
      }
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
    const report = { origin: url, profileDirectory: profile.directory, revision, state, loadMilliseconds,
      frameSamples, saveSamples, metrics: metrics.metrics, processes, steps, events };
    await writeFile(join(output, "browser-report.json"), JSON.stringify(report, null, 2));
    console.log(JSON.stringify({ state, scenes: events.filter(({ text }) => text?.startsWith("HORIZON_SCENE_LOADED=")) }));
    if (!state.ready) process.exitCode = 1;
  } catch (error) {
    if (chromium) await capture(chromium.cdp, join(output, "failure.png")).catch(() => {});
    await writeFile(join(output, "browser-failure.json"), JSON.stringify({
      origin: url, revision, error: error.message, frameSamples, saveSamples, steps, events,
    }, null, 2));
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
