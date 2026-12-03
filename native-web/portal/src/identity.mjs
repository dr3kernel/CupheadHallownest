const encoder = new TextEncoder();
export const tokenPattern = /^[A-Za-z0-9_-]{43}$/;

export function playerName(value) {
  if (typeof value !== "string") return null;
  const display = value.normalize("NFKC").trim().replace(/\s+/g, " ");
  if (display.length < 2 || display.length > 60 || /\p{C}/u.test(display)) return null;
  return { display, key: display.toLocaleLowerCase("pt-BR") };
}

export function newToken() {
  const bytes = crypto.getRandomValues(new Uint8Array(32));
  return btoa(String.fromCharCode(...bytes)).replaceAll("+", "-").replaceAll("/", "_").replace(/=+$/, "");
}

export async function hash(value) {
  const bytes = new Uint8Array(await crypto.subtle.digest("SHA-256", encoder.encode(value)));
  return Array.from(bytes, (byte) => byte.toString(16).padStart(2, "0")).join("");
}

export function equalHash(left, right) {
  let difference = 0;
  for (let i = 0; i < 64; i++) difference |= left.charCodeAt(i) ^ right.charCodeAt(i);
  return difference === 0;
}
