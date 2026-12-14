// Decision (2026-12-14): keep JWT in localStorage. The current Backend contract
// is hybrid POST /api/v1/auth/token used by the Vite SPA and Tauri desktop
// shell. Switching to HttpOnly cookies would change CSRF/CORS for Tauri and
// break existing login. Risk: XSS can steal tokens. Mitigations: CSP in
// index.html, no innerHTML of untrusted content, short-lived access tokens.
const ACCESS = "educore.accessToken";
const REFRESH = "educore.refreshToken";

export const tokenStore = {
  getAccess: () => localStorage.getItem(ACCESS),
  getRefresh: () => localStorage.getItem(REFRESH),
  set(accessToken: string, refreshToken: string) {
    localStorage.setItem(ACCESS, accessToken);
    localStorage.setItem(REFRESH, refreshToken);
  },
  clear() {
    localStorage.removeItem(ACCESS);
    localStorage.removeItem(REFRESH);
  },
};
