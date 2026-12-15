import type { ApiErrorBody } from "./api-types";
import { tokenStore } from "./token-store";

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly traceId?: string;
  readonly details?: Record<string, string[]>;

  constructor(status: number, body: Partial<ApiErrorBody>, fallback: string) {
    super(body.message || fallback);
    this.name = "ApiError";
    this.status = status;
    this.code = body.code || "HTTP_ERROR";
    this.traceId = body.traceId;
    this.details = body.details;
  }
}

const actAsStorageKey = "educore.actAsTeacherId";

export function getActAsTeacherId(): string | null {
  try {
    return typeof sessionStorage !== "undefined" ? sessionStorage.getItem(actAsStorageKey) : null;
  } catch {
    return null;
  }
}

export function setActAsTeacherId(teacherUserId: string | null): void {
  try {
    if (typeof sessionStorage === "undefined") return;
    if (teacherUserId) sessionStorage.setItem(actAsStorageKey, teacherUserId);
    else sessionStorage.removeItem(actAsStorageKey);
  } catch {
    /* optional */
  }
}

export function isDesktopShell(): boolean {
  return typeof window !== "undefined" && ("__TAURI_INTERNALS__" in window || "__TAURI__" in window);
}

export function resolveApiBase(): string {
  if (typeof window !== "undefined") {
    const override = window.localStorage.getItem("educore.apiBase")?.trim();
    if (override) return override.replace(/\/$/, "");
  }
  const env = (import.meta.env.VITE_API_BASE_URL || "").trim().replace(/\/$/, "");
  if (isDesktopShell()) {
    if (env.startsWith("http")) return env;
    return "http://127.0.0.1:8082/api/v1";
  }
  return env || "/api/v1";
}
const unsafeMethods = new Set(["POST", "PUT", "PATCH", "DELETE"]);
const publicWritePaths = new Set([
  "/auth/login",
  "/auth/token",
  "/auth/welcome",
  "/auth/refresh",
  "/auth/forgot-password",
  "/auth/reset-password",
  "/auth/accept-invitation",
]);
const csrfCookieName = import.meta.env.VITE_CSRF_COOKIE_NAME ||
  (window.location.protocol === "https:" ? "__Host-educore.csrf" : "educore.csrf");

function readCookie(name: string): string | undefined {
  const prefix = `${encodeURIComponent(name)}=`;
  const item = document.cookie.split(";").map((part) => part.trim()).find((part) => part.startsWith(prefix));
  return item ? decodeURIComponent(item.slice(prefix.length)) : undefined;
}

async function primeCsrfCookie(): Promise<void> {
  try {
    await fetch(`${resolveApiBase()}/auth/csrf`, { method: "GET", credentials: "include" });
  } catch {
    /* JWT mode still works without a CSRF cookie */
  }
}

export type TokenResponse = {
  accessToken: string;
  refreshToken: string;
  tokenType: string;
  accessExpiresAt: string;
  refreshExpiresAt: string;
  session: import("./api-types").Session;
};

let refreshInFlight: Promise<boolean> | null = null;

export function notifyAuthExpired(): void {
  tokenStore.clear();
  setActAsTeacherId(null);
  if (typeof window !== "undefined") {
    window.dispatchEvent(new CustomEvent("educore:auth-expired"));
  }
}

export async function refreshAccessToken(): Promise<boolean> {
  const refreshToken = tokenStore.getRefresh();
  if (!refreshToken) return false;
  if (refreshInFlight) return refreshInFlight;
  refreshInFlight = (async () => {
    try {
      const response = await fetch(`${resolveApiBase()}/auth/refresh`, {
        method: "POST",
        credentials: "include",
        headers: { Accept: "application/json", "Content-Type": "application/json" },
        body: JSON.stringify({ refreshToken }),
      });
      if (!response.ok) {
        notifyAuthExpired();
        return false;
      }
      const body = await response.json() as TokenResponse;
      tokenStore.set(body.accessToken, body.refreshToken);
      return true;
    } catch {
      return false;
    } finally {
      refreshInFlight = null;
    }
  })();
  return refreshInFlight;
}

async function parseError(response: Response): Promise<ApiError> {
  let body: Partial<ApiErrorBody> = {};
  try { body = await response.json() as ApiErrorBody; } catch { /* empty */ }
  const rawMessage = (body.message || "").trim();
  const isAuthError = response.status === 401 || /authentication is required|session has expired|refresh token/i.test(rawMessage);
  const message = isAuthError
    ? "انتهت جلستك، من فضلك سجّل الدخول مرة أخرى."
    : rawMessage || (response.status === 429 ? "طلبات كتير. استنى شوية وجرب تاني." : `فشل الطلب (${response.status}).`);
  return new ApiError(response.status, { ...body, message }, message);
}

export async function buildAuthHeaders(extra?: HeadersInit, method = "GET", normalizedPath = "/"): Promise<Headers> {
  const headers = new Headers(extra);
  const access = tokenStore.getAccess();
  if (access && !headers.has("Authorization")) headers.set("Authorization", `Bearer ${access}`);
  const actAsId = getActAsTeacherId();
  if (actAsId && !publicWritePaths.has(normalizedPath) && !normalizedPath.startsWith("/auth/logout") && !headers.has("X-EduCore-Act-As")) {
    headers.set("X-EduCore-Act-As", actAsId);
  }
  if (unsafeMethods.has(method.toUpperCase()) && !publicWritePaths.has(normalizedPath) && !isDesktopShell()) {
    if (!readCookie(csrfCookieName)) await primeCsrfCookie();
    const csrf = readCookie(csrfCookieName);
    if (csrf) headers.set("X-CSRF-Token", csrf);
  }
  return headers;
}

export async function apiRequest<T>(path: string, init: RequestInit = {}, retried = false): Promise<T> {
  const method = (init.method || "GET").toUpperCase();
  const normalizedPath = path.startsWith("/") ? path : `/${path}`;
  const headers = await buildAuthHeaders(init.headers, method, normalizedPath);
  headers.set("Accept", "application/json");
  if (init.body && !(init.body instanceof FormData) && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }

  const url = `${resolveApiBase()}${normalizedPath}`;
  let response: Response;
  try {
    response = await fetch(url, {
      ...init,
      method,
      headers,
      credentials: isDesktopShell() ? "omit" : "include",
    });
  } catch {
    throw new ApiError(0, { code: "NETWORK_ERROR" }, `تعذر الاتصال بالـ API على ${resolveApiBase()}. تأكد إن الباك شغال على المنفذ 8082.`);
  }

  if (response.status === 401 && !retried && !publicWritePaths.has(normalizedPath)) {
    if (await refreshAccessToken()) return apiRequest<T>(path, init, true);
    notifyAuthExpired();
  }

  if (!response.ok) throw await parseError(response);
  if (response.status === 204) return undefined as T;
  return await response.json() as T;
}

export function jsonBody(value: unknown): string {
  return JSON.stringify(value);
}

export function queryString(values: Record<string, string | number | undefined>): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) {
    if (value !== undefined && value !== "") params.set(key, String(value));
  }
  const result = params.toString();
  return result ? `?${result}` : "";
}

export function newIdempotencyKey(): string {
  return crypto.randomUUID();
}

export async function apiDownload(path: string): Promise<Blob> {
  const headers: Record<string, string> = { Accept: "application/octet-stream" };
  const access = tokenStore.getAccess();
  if (access) headers.Authorization = `Bearer ${access}`;
  const actAsId = getActAsTeacherId();
  if (actAsId) headers["X-EduCore-Act-As"] = actAsId;
  const response = await fetch(`${resolveApiBase()}${path.startsWith("/") ? path : `/${path}`}`, {
    credentials: isDesktopShell() ? "omit" : "include", headers,
  });
  if (response.status === 401 && await refreshAccessToken()) return apiDownload(path);
  if (!response.ok) throw await parseError(response);
  return response.blob();
}
