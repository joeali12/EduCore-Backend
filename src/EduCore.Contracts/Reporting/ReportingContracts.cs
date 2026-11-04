namespace EduCore.Contracts.Reporting;

public sealed record DashboardResponse(
    int ActiveStudents,
    int ActiveGroups,
    int SessionsToday,
    int AttendancePresentToday,
    decimal CollectedThisMonth,
    decimal OutstandingTotal,
    int OverdueInvoices,
    int AiJobsThisMonth);

public sealed record MonthlyFinanceRow(
    string Month,
    decimal Invoiced,
    decimal Collected,
    decimal Outstanding,
    decimal GrossCollected = 0m,
    decimal Reversals = 0m);

public sealed record PaymentReportRow(
    string PaymentNumber,
    string StudentName,
    decimal Amount,
    string Method,
    string Status,
    DateTimeOffset? PaidAt,
    decimal GrossAmount = 0m,
    decimal ReversedAmount = 0m);

public sealed record ExportTicketResponse(string FileName, string ContentType, byte[] Content, DateTimeOffset ExpiresAt);

public sealed record ExportJobResponse(
    Guid Id,
    string Status,
    string FileName,
    string? DownloadUrl,
    DateTimeOffset ExpiresAt,
    string? Error);
