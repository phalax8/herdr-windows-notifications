// Prepara los datos para toast.ps1. Funciones puras: no importa herdr, así que se prueba con Node.

const TITLE_LIMIT = 150;
const BODY_LIMIT = 900;
// La línea de comandos de Windows admite 32 767 caracteres.
const PAYLOAD_LIMIT = 24000;

// Todo lo que XML 1.0 no admite, incluidos los sustitutos sueltos.
const INVALID = /[^\t\n\r\u{20}-\u{D7FF}\u{E000}-\u{FFFD}\u{10000}-\u{10FFFF}]/gu;

function cut(text, limit) {
  if (text.length <= limit) return text;
  let end = limit - 1;
  // No separa las dos mitades de un emoji ni deja una unión colgando.
  const code = text.charCodeAt(end - 1);
  if (code >= 0xd800 && code <= 0xdbff) end--;
  return text.slice(0, end).replace(/\u200d+$/, "") + "…";
}

function clean(value, limit) {
  if (typeof value !== "string") return undefined;
  const text = value.replace(INVALID, "");
  return text.trim() ? cut(text, limit) : undefined;
}

/** Los datos para Windows. Lanza un error si no queda nada que mostrar. */
export function buildPayload(props) {
  const title = clean(props.title, TITLE_LIMIT);
  const body = clean(props.body, BODY_LIMIT);
  if (title === undefined && body === undefined) throw new Error("no text to show");
  const payload = { v: 1 };
  if (title !== undefined) payload.title = title;
  if (body !== undefined) payload.body = body;
  const { name, args } = props.action ?? {};
  if (typeof name === "string" && name) {
    payload.action = { name };
    // Como texto: así llega a herdr-app sin que nadie lo reescriba por el camino.
    if (args && Object.keys(args).length) payload.action.args = JSON.stringify(args);
  }
  return payload;
}

/** Un único argumento ASCII, sin espacios ni comillas. Lanza un error si no cabe. */
export function encodePayload(payload) {
  // encodeURIComponent deja la comilla simple tal cual.
  const encoded = encodeURIComponent(JSON.stringify(payload)).replaceAll("'", "%27");
  if (encoded.length > PAYLOAD_LIMIT) throw new Error("payload too long");
  return encoded;
}

// Notificaciones que deben verse en Herdr porque Windows no pudo: firma → cuándo se marcaron.
const internalOnce = new Map();
// Una marca sin usar no debe desviar una notificación igual que llegue más tarde.
const MARK_LIFE_MS = 5000;

function sorted(value) {
  if (Array.isArray(value)) return value.map(sorted);
  if (!value || typeof value !== "object") return value;
  return Object.fromEntries(Object.keys(value).sort().map((key) => [key, sorted(value[key])]));
}

/** Igual antes y después de pasar por notify(), que puede reordenar o completar los datos. */
export function signature({ title, body, level, icon, action, timeout }) {
  const { name, args } = action ?? {};
  return JSON.stringify([title || "", body || "", level || "info", icon || "", name || "", sorted(args ?? {}), timeout ?? null]);
}

/** Apunta que la próxima notificación como `props` va al aviso interno. */
export function markInternal(props, now = Date.now()) {
  const key = signature(props);
  internalOnce.set(key, [...(internalOnce.get(key) ?? []), now]);
}

/** Dice si `props` estaba marcada, y gasta una marca. */
export function takeInternal(props, now = Date.now()) {
  const key = signature(props);
  const marks = (internalOnce.get(key) ?? []).filter((time) => now - time < MARK_LIFE_MS);
  const marked = marks.shift() !== undefined;
  if (marks.length) internalOnce.set(key, marks);
  else internalOnce.delete(key);
  return marked;
}
