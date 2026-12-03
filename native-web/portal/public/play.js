import { presence } from "./session.js";

const status = document.querySelector("#status");
const canvas = document.querySelector("#game-canvas");
const progress = document.querySelector("#progress");
const fullscreen = document.querySelector("#fullscreen");
const localAsset = (path) => typeof path === "string" && /^\/game\/[a-zA-Z0-9][a-zA-Z0-9_.\/-]*$/.test(path)
  && !path.split("/").some((segment) => segment === ".." || segment === ".");

async function start() {
  const session = await fetch("/api/player/session");
  if (session.status === 401) { location.replace("/"); return; }
  if (!session.ok) throw new Error();
  const info = await session.json();
  presence(info.heartbeatSeconds, () => location.replace("/"));
  if (!info.buildReady) { status.textContent = "A versão para navegador ainda está em preparação."; return; }

  const response = await fetch("/game/build.json");
  if (!response.ok) throw new Error();
  const { loaderUrl, dataUrl, frameworkUrl, codeUrl, streamingAssetsUrl } = await response.json();
  if (![loaderUrl, dataUrl, frameworkUrl, codeUrl, streamingAssetsUrl].every(localAsset)) throw new Error();
  await new Promise((resolve, reject) => {
    const loader = document.createElement("script");
    loader.src = loaderUrl;
    loader.onload = resolve;
    loader.onerror = reject;
    document.head.append(loader);
  });
  canvas.hidden = false;
  progress.hidden = false;
  const instance = await globalThis.createUnityInstance(canvas, {
    dataUrl, frameworkUrl, codeUrl, streamingAssetsUrl,
  }, (value) => { progress.value = value; });
  fullscreen.hidden = !document.fullscreenEnabled;
  fullscreen.addEventListener("click", () => instance.SetFullscreen(1));
  progress.hidden = true;
  status.textContent = "";
  canvas.focus({ preventScroll: true });
}

start().catch(() => {
  canvas.hidden = true;
  progress.hidden = true;
  status.textContent = "Não foi possível carregar o jogo. Recarregue a página para tentar novamente.";
});
