import { feedback, post } from "./session.js";

const status = document.querySelector("#status");
const form = document.querySelector("#admin-login");

if (form) {
  form.addEventListener("submit", async (event) => {
    event.preventDefault();
    const button = form.querySelector("button");
    button.disabled = true;
    try {
      const response = await post("/api/admin/login", { token: new FormData(form).get("token") });
      if (response.ok) { form.reset(); location.replace("/admin"); }
      else status.textContent = await feedback(response, "Não foi possível entrar.");
    } catch { status.textContent = "Sem conexão. Tente novamente."; }
    finally { button.disabled = false; }
  });
} else {
  const refresh = document.querySelector("#refresh");
  const rows = document.querySelector("#players");
  const formatter = new Intl.DateTimeFormat("pt-BR", { dateStyle: "short", timeStyle: "short" });
  async function update() {
    if (refresh.disabled) return;
    refresh.disabled = true;
    try {
      const response = await fetch("/api/admin/players");
      if (response.status === 401) { rows.replaceChildren(); location.replace("/admin/login"); return; }
      if (!response.ok) { status.textContent = await feedback(response, "Não foi possível atualizar."); return; }
      const { players } = await response.json();
      rows.replaceChildren(...players.map(({ name, online, lastSeenAt }) => {
        const row = document.createElement("tr");
        row.insertCell().textContent = name;
        const state = row.insertCell();
        state.dataset.online = String(online);
        state.textContent = online ? "Online" : "Offline";
        row.insertCell().textContent = lastSeenAt ? formatter.format(lastSeenAt * 1000) : "Sem acesso";
        return row;
      }));
      status.textContent = players.length ? "" : "Nenhum convite cadastrado.";
    } catch { status.textContent = "Sem conexão. Tente novamente."; }
    finally { refresh.disabled = false; }
  }
  refresh.addEventListener("click", update);
  setInterval(() => { if (!document.hidden) void update(); }, 60000);
  void update();
  document.querySelector("#admin-logout").addEventListener("click", async () => {
    try {
      const response = await post("/api/admin/logout");
      if (response.ok) location.replace("/admin/login");
      else status.textContent = await feedback(response, "Não foi possível sair.");
    } catch { status.textContent = "Sem conexão. Tente novamente."; }
  });
}
