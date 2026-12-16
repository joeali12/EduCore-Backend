import { apiRequest, queryString } from "./api-client";
import type { DashboardReport, ExportJob, MonthlyFinanceRow, PaymentReportRow } from "./api-types";

export const reportsService = {
  dashboard() { return apiRequest<DashboardReport>("/reports/dashboard"); },
  monthlyFinance(months = 12) {
    return apiRequest<MonthlyFinanceRow[]>(`/reports/finance/monthly${queryString({ months })}`);
  },
  payments(from?: string, to?: string) {
    return apiRequest<PaymentReportRow[]>(`/reports/payments${queryString({ from, to })}`);
  },
  queuePaymentExport(from?: string, to?: string) {
    return apiRequest<ExportJob>(`/reports/payments/export${queryString({ from, to })}`, { method: "POST" });
  },
  exportJob(id: string) { return apiRequest<ExportJob>(`/reports/exports/${id}`); },
};
