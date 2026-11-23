using ClosedXML.Excel;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Common;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Reporting;
using EduCore.Domain.Academic;
using EduCore.Domain.Attendance;
using EduCore.Domain.Common;
using EduCore.Domain.Finance;
using EduCore.Domain.Learning;
using EduCore.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace EduCore.Infrastructure.Services;

public sealed class ReportingService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IClock clock,
    IObjectStorage? storage = null) : IReportingService
{
    private const string PaymentReportContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DashboardResponse> GetDashboardAsync(CancellationToken cancellationToken)
    {
        var timeZone = await TenantTimeZoneAsync(cancellationToken);
        var (utcStart, utcEnd) = LocalDayBounds(timeZone);
        var localToday = LocalDate(clock.UtcNow, timeZone);
        var monthStart = new DateOnly(localToday.Year, localToday.Month, 1);
        var monthStartUtc = LocalStartOfDay(monthStart, timeZone);
        var nextMonthStartUtc = LocalStartOfDay(monthStart.AddMonths(1), timeZone);

        var activeStudents = await db.Students.CountAsync(x => x.Status == StudentStatus.Active, cancellationToken);
        var activeGroups = await db.Groups.CountAsync(x => x.Status == GroupStatus.Active, cancellationToken);
        var sessionsToday = await db.ClassSessions.CountAsync(
            x => x.StartsAt >= utcStart && x.StartsAt < utcEnd && x.Status != ClassSessionStatus.Cancelled, cancellationToken);
        var presentToday = await db.AttendanceRecords.CountAsync(
            x => x.RecordedAt >= utcStart && x.RecordedAt < utcEnd && x.Status == AttendanceStatus.Present, cancellationToken);
        // "Collected" is the net cash movement for the current tenant-local
        // month: gross payments completed in the month minus reversals issued
        // during the month. Reversals belong to the period in which they occur,
        // not retroactively to the original payment month.
        var grossCollected = await db.Payments.AsNoTracking()
            .Where(x => (x.Status == PaymentStatus.Completed || x.Status == PaymentStatus.Reversed) &&
                        x.PaidAt >= monthStartUtc && x.PaidAt < nextMonthStartUtc)
            .Join(db.PaymentAllocations.AsNoTracking(), p => p.Id, a => a.PaymentId,
                (_, a) => a.Amount)
            .SumAsync(x => (decimal?)x, cancellationToken) ?? 0m;
        var reversals = await db.Reversals.AsNoTracking()
            .Where(x => x.CreatedAt >= monthStartUtc && x.CreatedAt < nextMonthStartUtc)
            .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var collected = grossCollected - reversals;
        var outstanding = await db.Invoices
            .Where(x => x.Status != InvoiceStatus.Void && x.Status != InvoiceStatus.Paid)
            .SumAsync(x => (decimal?)(x.TotalAmount - x.PaidAmount), cancellationToken) ?? 0m;
        var overdue = await db.Invoices.CountAsync(
            x => x.Status != InvoiceStatus.Void && x.Status != InvoiceStatus.Paid && x.DueDate < localToday, cancellationToken);
        var aiJobs = await db.AiJobs.CountAsync(x => x.CreatedAt >= monthStartUtc, cancellationToken);

        return new DashboardResponse(activeStudents, activeGroups, sessionsToday, presentToday,
            Money.Round(collected), Money.Round(outstanding), overdue, aiJobs);
    }

    public async Task<IReadOnlyList<MonthlyFinanceRow>> GetMonthlyFinanceAsync(int months, CancellationToken cancellationToken)
    {
        months = Math.Clamp(months, 1, 36);
        var timeZone = await TenantTimeZoneAsync(cancellationToken);
        var localToday = LocalDate(clock.UtcNow, timeZone);
        var startMonth = new DateOnly(localToday.Year, localToday.Month, 1).AddMonths(-(months - 1));
        var start = LocalStartOfDay(startMonth, timeZone);

        var invoices = await db.Invoices.AsNoTracking()
            .Where(x => x.IssueDate >= startMonth && x.Status != InvoiceStatus.Void)
            .Select(x => new { x.IssueDate, x.TotalAmount })
            .ToListAsync(cancellationToken);
        var paymentRows = await (
                from payment in db.Payments.AsNoTracking()
                join allocation in db.PaymentAllocations.AsNoTracking() on payment.Id equals allocation.PaymentId
                where (payment.Status == PaymentStatus.Completed || payment.Status == PaymentStatus.Reversed) &&
                      payment.PaidAt >= start
                select new { payment.PaidAt, allocation.Amount })
            .ToListAsync(cancellationToken);
        var collectedRows = paymentRows
            .Where(x => x.PaidAt is not null)
            .Select(x => new
            {
                Month = LocalDate(x.PaidAt!.Value, timeZone),
                x.Amount
            })
            .ToList();
        var reversalRows = await db.Reversals.AsNoTracking()
            .Where(x => x.CreatedAt >= start)
            .Select(x => new { x.CreatedAt, x.Amount })
            .ToListAsync(cancellationToken);

        var rows = new List<MonthlyFinanceRow>();
        for (var i = 0; i < months; i++)
        {
            var month = startMonth.AddMonths(i);
            var next = month.AddMonths(1);
            var invoiced = invoices.Where(x => x.IssueDate >= month && x.IssueDate < next).Sum(x => x.TotalAmount);
            var gross = collectedRows.Where(x => x.Month >= month && x.Month < next).Sum(x => x.Amount);
            var reversals = reversalRows
                .Where(x => LocalDate(x.CreatedAt, timeZone) >= month && LocalDate(x.CreatedAt, timeZone) < next)
                .Sum(x => x.Amount);
            var collected = gross - reversals;
            rows.Add(new MonthlyFinanceRow(month.ToString("yyyy-MM"), Money.Round(invoiced), Money.Round(collected),
                Money.Round(Math.Max(0m, invoiced - collected)), Money.Round(gross), Money.Round(reversals)));
        }

        return rows;
    }

    public async Task<IReadOnlyList<PaymentReportRow>> GetPaymentReportAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        ValidateReportRange(from, to);

        var timeZone = await TenantTimeZoneAsync(cancellationToken);
        var fromUtc = LocalStartOfDay(from, timeZone);
        var toUtc = LocalStartOfDay(to.AddDays(1), timeZone);
        var payments = await db.Payments.AsNoTracking()
            .Where(x => (x.Status == PaymentStatus.Completed || x.Status == PaymentStatus.Reversed) &&
                        x.PaidAt >= fromUtc && x.PaidAt < toUtc)
            .OrderBy(x => x.PaidAt)
            .ToListAsync(cancellationToken);
        var paymentIds = payments.Select(x => x.Id).ToList();
        var allocations = await db.PaymentAllocations.AsNoTracking()
            .Where(x => paymentIds.Contains(x.PaymentId))
            .ToListAsync(cancellationToken);
        var byPayment = allocations.GroupBy(x => x.PaymentId).ToDictionary(x => x.Key, x => x.ToList());
        var names = await StudentNamesAsync(payments.Select(x => x.StudentId), cancellationToken);

        return payments
            // A completed payment with no allocation has no retained revenue.
            // Fail closed rather than presenting the unallocated amount as cash.
            .Where(x => byPayment.ContainsKey(x.Id))
            .Select(x =>
            {
                var rows = byPayment[x.Id];
                var gross = rows.Sum(a => a.Amount);
                var reversed = rows.Sum(a => a.ReversedAmount);
                var net = Math.Max(0m, gross - reversed);
                return new PaymentReportRow(
                    x.Number,
                    names.GetValueOrDefault(x.StudentId, string.Empty),
                    Money.Round(net),
                    x.Method.ToString(),
                    EffectiveStatus(x.Status, gross, reversed).ToString(),
                    x.PaidAt,
                    Money.Round(gross),
                    Money.Round(reversed));
            }).ToList();
    }

    public async Task<ExportTicketResponse> ExportPaymentsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var content = await BuildPaymentExportAsync(from, to, cancellationToken);
        var rows = await GetPaymentReportAsync(from, to, cancellationToken);
        var tenantId = TenantScope.RequireTenant(tenantContext);
        await audit.WriteAsync(tenantId, TenantScope.RequireUser(tenantContext), AuditActorType.User,
            "report.payments.exported", "PaymentReport", null, null,
            new { from, to, rowCount = rows.Count, format = "xlsx" }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new ExportTicketResponse($"payments-{from:yyyyMMdd}-{to:yyyyMMdd}.xlsx", PaymentReportContentType,
            content, clock.UtcNow.AddHours(1));
    }

    public async Task<byte[]> BuildPaymentExportAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var rows = await GetPaymentReportAsync(from, to, cancellationToken);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Payments");
        var headers = new[] { "PaymentNumber", "StudentName", "GrossAmount", "ReversedAmount", "Amount", "Currency", "Method", "Status", "PaidAt" };
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        var row = 2;
        foreach (var item in rows)
        {
            sheet.Cell(row, 1).Value = ExcelSafety.Text(item.PaymentNumber);
            sheet.Cell(row, 2).Value = ExcelSafety.Text(item.StudentName);
            sheet.Cell(row, 3).Value = item.GrossAmount;
            sheet.Cell(row, 4).Value = item.ReversedAmount;
            sheet.Cell(row, 5).Value = item.Amount;
            sheet.Cell(row, 6).Value = Money.Currency;
            sheet.Cell(row, 7).Value = item.Method;
            sheet.Cell(row, 8).Value = item.Status;
            if (item.PaidAt is { } paidAt)
            {
                sheet.Cell(row, 9).Value = paidAt.UtcDateTime;
                sheet.Cell(row, 9).Style.DateFormat.Format = "yyyy-mm-dd hh:mm";
            }
            row++;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(1, 60);
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    public async Task<ExportJobResponse> QueuePaymentExportAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        ValidateExportRange(from, to);
        if (storage?.IsConfigured != true)
        {
            throw new ProviderNotConfiguredException(storage?.Name ?? "Amazon S3");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;
        var expiresAt = now.AddHours(24);
        var jobId = Guid.NewGuid();
        var fileName = $"payments-{from:yyyyMMdd}-{to:yyyyMMdd}.xlsx";
        var objectKey = $"tenants/{tenantId:N}/exports/{jobId:N}/{fileName}";
        var job = new BackgroundJob
        {
            Id = jobId,
            TenantId = tenantId,
            JobType = "report.payments.export",
            PayloadJson = JsonSerializer.Serialize(new PaymentExportPayload(from, to, objectKey, fileName, expiresAt), JsonOptions),
            Status = BackgroundJobStatus.Queued,
            ScheduledAt = now,
            NextAttemptAt = now,
            IdempotencyKey = $"payment-report:{jobId:N}",
            CreatedAt = now
        };
        db.BackgroundJobs.Add(job);
        db.BackgroundJobs.Add(new BackgroundJob
        {
            TenantId = tenantId,
            JobType = "report.export.delete",
            PayloadJson = JsonSerializer.Serialize(new { objectKey, exportJobId = jobId }, JsonOptions),
            Status = BackgroundJobStatus.Queued,
            ScheduledAt = expiresAt,
            NextAttemptAt = expiresAt,
            IdempotencyKey = $"payment-report-expiry:{jobId:N}",
            CreatedAt = now
        });
        await audit.WriteAsync(tenantId, userId, AuditActorType.User, "report.payments.export_queued",
            "PaymentReport", jobId, null, new { from, to, fileName, expiresAt }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new ExportJobResponse(jobId, "Queued", fileName, null, expiresAt, null);
    }

    public async Task<ExportJobResponse> GetExportAsync(Guid id, CancellationToken cancellationToken, string? expectedJobType = null)
    {
        // Polling endpoints must be bound to the export family they expose.
        // Without this filter a ReportsRead caller could resolve a student
        // export (PII) by ID, or vice versa.
        var job = await db.BackgroundJobs.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id &&
                (expectedJobType == null
                    ? x.JobType == "report.payments.export" || x.JobType == "academic.students.export"
                    : x.JobType == expectedJobType), cancellationToken)
            ?? throw new DomainException("EXPORT_NOT_FOUND", "Export job not found.");
        var payload = JsonSerializer.Deserialize<PaymentExportPayload>(job.PayloadJson, JsonOptions)
            ?? throw new DomainException("EXPORT_UNAVAILABLE", "The export job is unavailable.");
        string? downloadUrl = null;
        var status = job.Status.ToString();
        var auditEntityType = job.JobType == "academic.students.export" ? "StudentExport" : "PaymentReport";
        if (job.Status == BackgroundJobStatus.Succeeded && payload.ExpiresAt > clock.UtcNow)
        {
            if (storage?.IsConfigured != true)
            {
                throw new ProviderNotConfiguredException(storage?.Name ?? "Amazon S3");
            }
            downloadUrl = await storage!.CreateDownloadUrlAsync(payload.ObjectKey, TimeSpan.FromMinutes(10), cancellationToken);
            var tenantId = TenantScope.RequireTenant(tenantContext);
            await audit.WriteAsync(tenantId, TenantScope.RequireUser(tenantContext), AuditActorType.User,
                "report.export.download_ticket.created", auditEntityType, job.Id, null,
                new { payload.FileName, expiresAt = clock.UtcNow.AddMinutes(10) }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (job.Status == BackgroundJobStatus.Succeeded)
        {
            status = "Expired";
        }

        return new ExportJobResponse(job.Id, status, payload.FileName, downloadUrl,
            payload.ExpiresAt, job.Status is BackgroundJobStatus.Failed or BackgroundJobStatus.DeadLettered
                ? "The export could not be generated. Contact support with the export ID."
                : null);
    }

    private static PaymentStatus EffectiveStatus(PaymentStatus status, decimal gross, decimal reversed) =>
        status switch
        {
            PaymentStatus.Completed when gross > 0 && reversed >= gross => PaymentStatus.Reversed,
            PaymentStatus.Reversed when reversed < gross => PaymentStatus.Completed,
            _ => status
        };

    private static void ValidateExportRange(DateOnly from, DateOnly to) => ValidateReportRange(from, to);

    private static void ValidateReportRange(DateOnly from, DateOnly to)
    {
        if (to < from)
        {
            throw new DomainException("INVALID_DATE_RANGE", "The report end date cannot be before the start date.");
        }
        if (to == DateOnly.MaxValue)
        {
            throw new DomainException("INVALID_DATE_RANGE", "The report end date is outside the supported range.");
        }
        if (to.DayNumber - from.DayNumber > 366)
        {
            throw new DomainException("REPORT_RANGE_TOO_LARGE", "A payment report cannot cover more than 367 calendar days.");
        }
    }

    private sealed record PaymentExportPayload(DateOnly From, DateOnly To, string ObjectKey, string FileName, DateTimeOffset ExpiresAt);

    private async Task<Dictionary<Guid, string>> StudentNamesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        if (distinct.Count == 0)
        {
            return [];
        }

        return await db.Students.AsNoTracking()
            .Where(x => distinct.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.FullName, cancellationToken);
    }

    private async Task<TimeZoneInfo> TenantTimeZoneAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.TenantId ?? throw new TenantContextRequiredException();
        var timeZoneId = await db.Tenants.AsNoTracking()
            .Where(x => x.Id == tenantId)
            .Select(x => x.TimeZoneId)
            .SingleAsync(cancellationToken);
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    private (DateTimeOffset Start, DateTimeOffset End) LocalDayBounds(TimeZoneInfo timeZone)
    {
        var localToday = LocalDate(clock.UtcNow, timeZone);
        return (LocalStartOfDay(localToday, timeZone), LocalStartOfDay(localToday.AddDays(1), timeZone));
    }

    private static DateOnly LocalDate(DateTimeOffset instant, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, timeZone).DateTime);

    private static DateTimeOffset LocalStartOfDay(DateOnly date, TimeZoneInfo timeZone)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        // Some zones move their clocks at midnight. A nonexistent local
        // midnight must be advanced to the first valid instant; an ambiguous
        // midnight must select the earlier occurrence so the day window still
        // covers the full local day.
        while (timeZone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        var offset = timeZone.IsAmbiguousTime(local)
            ? timeZone.GetAmbiguousTimeOffsets(local).Max()
            : timeZone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
