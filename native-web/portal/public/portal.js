import { feedback, post, presence } from "./session.js";

const form = document.querySelector("#player-form");
const player = document.querySelector("#player");
const status = document.querySelector("#status");
const play = document.querySelector("#play");
let stop = () => {};

function signedOut(message = "") {
  stop();
  player.hidden = true;
  form.hidden = false;
  status.textContent = message;
}

async function restore() {
  const response = await fetch("/api/player/session");
  if (response.status === 401) { signedOut(); return; }
  if (!response.ok) { status.textContent = await feedback(response, "Não foi possível consultar a sessão."); return; }
  const session = await response.json();
  form.reset();
  form.hidden = true;
  player.hidden = false;
  document.querySelector("#greeting").textContent = `Olá, ${session.name}.`;
  play.disabled = !session.buildReady;
  status.textContent = session.buildReady ? "" : "A versão para navegador ainda está em preparação.";
  stop();
  stop = presence(session.heartbeatSeconds, () => signedOut("Sua sessão expirou. Entre novamente."));
}

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  const fields = new FormData(form);
  const button = form.querySelector("button");
  button.disabled = true;
  status.textContent = "";
  try {
    const response = await post("/api/player/login", { name: fields.get("name"), invite: fields.get("invite") });
    if (response.ok) await restore();
    else status.textContent = await feedback(response, "Não foi possível entrar.");
  } catch { status.textContent = "Sem conexão. Tente novamente."; }
  finally { button.disabled = false; }
});

play.addEventListener("click", () => location.assign("/play"));
document.querySelector("#logout").addEventListener("click", async (event) => {
  const button = event.currentTarget;
  button.disabled = true;
  try {
    const response = await post("/api/player/logout");
    if (response.ok) signedOut();
    else status.textContent = await feedback(response, "Não foi possível encerrar a sessão.");
  } catch { status.textContent = "Sem conexão. Tente novamente."; }
  finally { button.disabled = false; }
});

restore().catch(() => { status.textContent = "Sem conexão. Tente novamente."; });
