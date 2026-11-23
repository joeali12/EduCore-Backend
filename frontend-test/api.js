/**
 * Thin fetch wrapper for the EduCore BFF cookie + CSRF contract.
 * credentials:include sends educore.sid; mutating calls send X-CSRF-Token
 * matching the readable educore.csrf cookie.
 */
const CSRF_COOKIE = "educore.csrf";
const CSRF_HEADER = "X-CSRF-Token";

export function getApiBase() {
  const stored = localStorage.getItem("educore.apiBase");
  if (stored) {
    return stored.replace(/\/$/, "");
  }
  return "http://localhost:8082";
}

export function setApiBase(url) {
  localStorage.setItem("educore.apiBase", url.replace(/\/$/, ""));
}

function readCookie(name) {
  const parts = document.cookie.split(";").map((p) => p.trim());
  for (const part of parts) {
    if (part.startsWith(`${name}=`)) {
      return decodeURIComponent(part.slice(name.length + 1));
    }
  }
  return null;
}

function idempotencyKey(prefix) {
  if (crypto.randomUUID) {
    return `${prefix}-${crypto.randomUUID()}`;
  }
  return `${prefix}-${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

export async function api(path, options = {}) {
  const method = (options.method || "GET").toUpperCase();
  const headers = new Headers(options.headers || {});
  if (options.body != null && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }

  const mutating = !["GET", "HEAD", "OPTIONS"].includes(method);
  if (mutating) {
    const csrf = readCookie(CSRF_COOKIE);
    if (csrf) {
      headers.set(CSRF_HEADER, csrf);
    }
    if (options.idempotent && !headers.has("Idempotency-Key")) {
      headers.set("Idempotency-Key", idempotencyKey(options.idempotent));
    }
  }

  const response = await fetch(`${getApiBase()}${path}`, {
    method,
    headers,
    body: options.body == null ? undefined : typeof options.body === "string"
      ? options.body
      : JSON.stringify(options.body),
    credentials: "include",
  });

  const text = await response.text();
  let data = null;
  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      data = text;
    }
  }

  if (!response.ok) {
    const message = data && typeof data === "object"
      ? `${data.code || response.status}: ${data.message || response.statusText}`
      : `${response.status}: ${response.statusText}`;
    const error = new Error(message);
    error.status = response.status;
    error.payload = data;
    throw error;
  }

  return { status: response.status, data, headers: response.headers };
}

export async function ensureCsrf() {
  await api("/api/v1/auth/csrf", { method: "GET" });
}
