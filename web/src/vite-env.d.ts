/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_BASE_URL?: string;
  readonly VITE_CSRF_COOKIE_NAME?: string;
  readonly VITE_AUTH_MODE?: "preview" | "api";
  readonly VITE_PREVIEW_ACCOUNTS?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
