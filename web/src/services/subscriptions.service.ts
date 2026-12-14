import { apiRequest, jsonBody } from "./api-client";

export type SubscriptionPlan = { id: string; code: string; name: string; monthlyPrice: number; currency: string; aiMonthlyQuota: number; maxStudents: number; maxStaff: number };
export type Subscription = { id: string; planCode: string; planName: string; status: string; currentPeriodStart: string; currentPeriodEnd: string; graceEndsAt: string | null; nextBillingDate: string; newPaidOperationsAllowed: boolean; aiMonthlyQuota: number };

export const subscriptionsService = {
  plans() { return apiRequest<SubscriptionPlan[]>("/subscription/plans"); },
  current() { return apiRequest<Subscription>("/subscription/"); },
  changeTenantPlan(tenantId: string, planCode: string) {
    return apiRequest<Subscription>(`/platform/tenants/${tenantId}/subscription`, { method: "POST", body: jsonBody({ planCode }) });
  },
};
