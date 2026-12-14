import { apiRequest, jsonBody, type TokenResponse } from "./api-client";
import { tokenStore } from "./token-store";
import type { LoginResult, Membership, Session } from "./api-types";

function persist(tokens: TokenResponse) {
  tokenStore.set(tokens.accessToken, tokens.refreshToken);
  return tokens;
}

export const authService = {
  async login(email: string, password: string, tenantId?: string) {
    const username = email.trim();
    const tokens = persist(await apiRequest<TokenResponse>(
      username.includes("@") ? "/auth/token" : "/auth/student-token",
      { method: "POST", body: jsonBody(username.includes("@") ? { email: username, password, tenantId } : { username, password, tenantId }) },
    ));
    return { session: tokens.session, expiresAt: tokens.accessExpiresAt } satisfies LoginResult;
  },
  async activateStudent(input: { username: string; token: string; password: string }) {
    const tokens = persist(await apiRequest<TokenResponse>("/auth/activate-student", {
      method: "POST", body: jsonBody(input),
    }));
    return { session: tokens.session, expiresAt: tokens.accessExpiresAt } satisfies LoginResult;
  },
  async welcome(input: { fullName: string; email: string; password: string; workspaceName: string; type: string }) {
    const tokens = persist(await apiRequest<TokenResponse>("/auth/welcome", {
      method: "POST", body: jsonBody(input),
    }));
    return { session: tokens.session, expiresAt: tokens.accessExpiresAt } satisfies LoginResult;
  },
  session() { return apiRequest<Session>("/auth/session"); },
  async logout() {
    try { await apiRequest<void>("/auth/logout", { method: "POST" }); }
    finally { tokenStore.clear(); }
  },
  switchTenant(tenantId: string) {
    return apiRequest<LoginResult>("/auth/switch-tenant", { method: "POST", body: jsonBody({ tenantId }) });
  },
  requestPasswordReset(email: string) {
    return apiRequest<void>("/auth/forgot-password", { method: "POST", body: jsonBody({ email }) });
  },
  resetPassword(token: string, newPassword: string) {
    return apiRequest<void>("/auth/reset-password", { method: "POST", body: jsonBody({ token, newPassword }) });
  },
  acceptInvitation(token: string, fullName: string, password: string) {
    return apiRequest<void>("/auth/accept-invitation", { method: "POST", body: jsonBody({ token, fullName, password }) });
  },
  memberships() { return apiRequest<Membership[]>("/auth/memberships"); },
  invite(input: { email: string; fullName?: string; role: string; permissions?: string[] }) {
    return apiRequest<{ invitationId: string; email: string; expiresAt: string; developmentToken: string | null }>(
      "/auth/invitations", { method: "POST", body: jsonBody(input) },
    );
  },
  updateMembership(membershipId: string, input: { role?: string; permissions?: string[]; status?: string }) {
    return apiRequest<Membership>(`/auth/memberships/${membershipId}`, { method: "PATCH", body: jsonBody(input) });
  },
};
