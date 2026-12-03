export async function post(path, data) {
  return fetch(path, {
    method: "POST",
    ...(data && { headers: { "Content-Type": "application/json" }, body: JSON.stringify(data) }),
  });
}

export async function feedback(response, fallback) {
  try { return (await response.json()).error || fallback; } catch { return fallback; }
}

export function presence(seconds, expired) {
  let timer;
  let running = true;
  async function tick() {
    try {
      const response = await post("/api/player/heartbeat");
      if (response.status === 401) { running = false; expired(); }
    } catch { /* The next interval retries transient connection failures. */ }
    if (running) timer = setTimeout(tick, seconds * 1000);
  }
  void tick();
  return () => { running = false; clearTimeout(timer); };
}
