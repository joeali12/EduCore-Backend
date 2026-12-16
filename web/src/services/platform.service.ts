import { apiRequest, jsonBody, queryString } from "./api-client";

export const platformService = {
  tenants() { return apiRequest<unknown[]>("/platform/tenants"); },
  tenant(tenantId: string) { return apiRequest<unknown>(`/platform/tenants/${tenantId}`); },
  provisionTenant(input: Record<string, unknown>) {
    return apiRequest<unknown>("/platform/tenants", { method: "POST", body: jsonBody(input) });
  },
  auditLogs(limit = 100) { return apiRequest<unknown[]>(`/platform/audit-logs${queryString({ limit })}`); },
  retentionPolicies() { return apiRequest<unknown[]>("/platform/retention/policies"); },
  createRetentionPolicy(input: { tenantId?: string; dataClass: string; retentionMonths: number; enabled: boolean }) {
    return apiRequest<unknown>("/platform/retention/policies", { method: "POST", body: jsonBody(input) });
  },
  runRetention(input: { tenantId?: string; dataClass: string; dryRun: boolean }) {
    return apiRequest<unknown>("/platform/retention/runs", { method: "POST", body: jsonBody(input) });
  },
  legalHolds(tenantId: string) { return apiRequest<unknown[]>(`/platform/retention/legal-holds${queryString({ tenantId })}`); },
  createLegalHold(input: { tenantId: string; entityType: string; entityId: string; reason: string }) {
    return apiRequest<unknown>("/platform/retention/legal-holds", { method: "POST", body: jsonBody(input) });
  },
  releaseLegalHold(holdId: string) { return apiRequest<unknown>(`/platform/retention/legal-holds/${holdId}/release`, { method: "POST" }); },
  providerReadiness() { return apiRequest<unknown[]>("/platform/providers"); },
  disableUser(userId: string) { return apiRequest<unknown>(`/platform/users/${userId}/disable`, { method: "POST" }); },
};
