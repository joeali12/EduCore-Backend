import { apiRequest, jsonBody, newIdempotencyKey, queryString } from "./api-client";
import type { ApiPage, Expense, Invoice, Payment } from "./api-types";

export const financeService = {
  invoices(cursor?: string, limit = 50, status?: string) {
    return apiRequest<ApiPage<Invoice>>(`/invoices/${queryString({ cursor, limit, status })}`);
  },
  invoice(id: string) { return apiRequest<Invoice>(`/invoices/${id}`); },
  createInvoice(input: {
    studentId: string; groupId?: string; issueDate: string; dueDate: string;
    lines: { description: string; quantity: number; unitAmount: number }[]; notes?: string;
  }) { return apiRequest<Invoice>("/invoices/", { method: "POST", body: jsonBody(input) }); },
  voidInvoice(id: string) { return apiRequest<Invoice>(`/invoices/${id}/void`, { method: "POST" }); },
  payments(cursor?: string, limit = 50) { return apiRequest<ApiPage<Payment>>(`/payments/${queryString({ cursor, limit })}`); },
  collectF6(studentId: string, amount: number, extra?: {
    groupId?: string; billingKind?: "Monthly" | "Session"; notes?: string;
  }) {
    return apiRequest<unknown>("/payments/f6-collect", {
      method: "POST",
      headers: { "Idempotency-Key": newIdempotencyKey() },
      body: jsonBody({
        studentId,
        amount,
        groupId: extra?.groupId,
        billingKind: extra?.billingKind || "Monthly",
        billingMonth: new Date().toISOString().slice(0, 10),
        sendParentMessage: false,
        notes: extra?.notes,
      }),
    });
  },
  createPayment(input: {
    studentId: string; amount: number; method: string;
    allocations: { invoiceId: string; amount: number }[]; notes?: string;
    provider?: string; providerReference?: string;
  }) {
    return apiRequest<Payment>("/payments/", {
      method: "POST", headers: { "Idempotency-Key": newIdempotencyKey() }, body: jsonBody(input),
    });
  },
  reversePayment(id: string, input: { type: string; amount: number; reason: string; providerReference?: string }) {
    return apiRequest<Payment>(`/payments/${id}/reverse`, {
      method: "POST", headers: { "Idempotency-Key": newIdempotencyKey() }, body: jsonBody(input),
    });
  },
  receipt(paymentId: string) { return apiRequest<unknown>(`/payments/${paymentId}/receipt`, { method: "POST" }); },
  expenses(cursor?: string, limit = 50) { return apiRequest<ApiPage<Expense>>(`/expenses/${queryString({ cursor, limit })}`); },
  createExpense(input: { category: string; vendor?: string; expenseDate: string; amount: number; notes?: string }) {
    return apiRequest<Expense>("/expenses/", { method: "POST", body: jsonBody(input) });
  },
  reconcile(input: {
    paymentId?: string; paymentAttemptId?: string; provider: string;
    providerEventId: string; status: string; detailsJson?: string;
  }) { return apiRequest<unknown>("/reconciliations", { method: "POST", body: jsonBody(input) }); },
};
