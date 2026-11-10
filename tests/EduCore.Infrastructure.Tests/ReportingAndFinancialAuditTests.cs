using ClosedXML.Excel;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Contracts.Finance;
using EduCore.Domain.Common;
using EduCore.Domain.Finance;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class ReportingAndFinancialAuditTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Partially_reversed_payment_reports_net_amount_with_gross_and_reversals()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        await MarkPaidAsync(fixture);
        var opened = await OpenTenantAsync(fixture.TenantId);
        await using var db = opened.Db;
        var finance = CreateFinanceService(db, opened.Context);
        var reporting = CreateReportingService(db, opened.Context);

        var reversed = await finance.ReversePaymentAsync(fixture.PaymentId,
            new ReversePaymentRequest("Refund", 40m, "partial refund", null), "partial-refund-key", CancellationToken.None);

        Assert.Equal(60m, reversed.Amount);
        Assert.Equal("Completed", reversed.Status);
        Assert.Equal(60m, Assert.Single(reversed.Allocations).Amount);

        var payments = await finance.ListPaymentsAsync(null, 50, CancellationToken.None);
        var listed = Assert.Single(payments.Items);
        Assert.Equal(60m, listed.Amount);
        Assert.Equal("Completed", listed.Status);

        var today = TenantToday();
        var report = await reporting.GetPaymentReportAsync(today, today, CancellationToken.None);
        var row = Assert.Single(report);
        Assert.Equal(60m, row.Amount);
        Assert.Equal(100m, row.GrossAmount);
        Assert.Equal(40m, row.ReversedAmount);
        Assert.Equal("Completed", row.Status);

        var month = await reporting.GetMonthlyFinanceAsync(1, CancellationToken.None);
        var monthRow = Assert.Single(month);
        Assert.Equal(60m, monthRow.Collected);
        Assert.Equal(100m, monthRow.GrossCollected);
        Assert.Equal(40m, monthRow.Reversals);

        var dashboard = await reporting.GetDashboardAsync(CancellationToken.None);
        Assert.Equal(60m, dashboard.CollectedThisMonth);
        Assert.Equal(40m, await postgres.ReadAsync<decimal>(
            "SELECT reversed_amount FROM finance.payment_allocations WHERE payment_id=@id",
            new { id = fixture.PaymentId }));
        Assert.Equal(40m, await postgres.ReadAsync<decimal>(
            "SELECT sum(amount) FROM finance.reversals WHERE payment_id=@id",
            new { id = fixture.PaymentId }));

        var export = await reporting.BuildPaymentExportAsync(today, today, CancellationToken.None);
        using var workbook = new XLWorkbook(new MemoryStream(export));
        var sheet = workbook.Worksheet("Payments");
        Assert.Equal("GrossAmount", sheet.Cell(1, 3).GetString());
        Assert.Equal("ReversedAmount", sheet.Cell(1, 4).GetString());
        Assert.Equal("Amount", sheet.Cell(1, 5).GetString());
        Assert.Equal(100m, sheet.Cell(2, 3).GetValue<decimal>());
        Assert.Equal(40m, sheet.Cell(2, 4).GetValue<decimal>());
        Assert.Equal(60m, sheet.Cell(2, 5).GetValue<decimal>());
    }

    [Fact]
    public async Task Fully_reversed_payment_reports_zero_and_derived_reversed_status_without_rewriting_original_fields()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        await MarkPaidAsync(fixture);
        var opened = await OpenTenantAsync(fixture.TenantId);
        await using var db = opened.Db;
        var finance = CreateFinanceService(db, opened.Context);
        var reporting = CreateReportingService(db, opened.Context);

        var reversed = await finance.ReversePaymentAsync(fixture.PaymentId,
            new ReversePaymentRequest("Refund", 100m, "full refund", null), "full-refund-key", CancellationToken.None);

        Assert.Equal(0m, reversed.Amount);
        Assert.Equal("Reversed", reversed.Status);
        Assert.Equal(0m, Assert.Single(reversed.Allocations).Amount);

        var today = TenantToday();
        var row = Assert.Single(await reporting.GetPaymentReportAsync(today, today, CancellationToken.None));
        Assert.Equal(0m, row.Amount);
        Assert.Equal(100m, row.GrossAmount);
        Assert.Equal(100m, row.ReversedAmount);
        Assert.Equal("Reversed", row.Status);

        var monthRow = Assert.Single(await reporting.GetMonthlyFinanceAsync(1, CancellationToken.None));
        Assert.Equal(0m, monthRow.Collected);
        Assert.Equal(100m, monthRow.GrossCollected);
        Assert.Equal(100m, monthRow.Reversals);

        var dashboard = await reporting.GetDashboardAsync(CancellationToken.None);
        Assert.Equal(0m, dashboard.CollectedThisMonth);

        Assert.Equal("Completed", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.payments WHERE id=@id", new { id = fixture.PaymentId }));
        Assert.Equal(100m, await postgres.ReadAsync<decimal>(
            "SELECT amount FROM finance.payments WHERE id=@id", new { id = fixture.PaymentId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.reversals WHERE payment_id=@id", new { id = fixture.PaymentId }));
    }

    [Fact]
    public async Task Payment_report_and_export_exclude_pending_and_failed_payments()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        await MarkPaidAsync(fixture);
        await postgres.ExecuteAsync("""
            INSERT INTO finance.payments
                (id,number,student_id,amount,currency,method,source,status,recorded_by_user_id,
                 tenant_id,created_at,updated_at)
            VALUES (@pendingId,@pendingNumber,@student,100,'EGP','Online','Provider','Pending',@user,@tenant,now(),now()),
                   (@failedId,@failedNumber,@student,100,'EGP','Online','Provider','Failed',@user,@tenant,now(),now());
            INSERT INTO finance.payment_allocations
                (id,payment_id,invoice_id,amount,reversed_amount,tenant_id,created_at,updated_at)
            VALUES (@pendingAllocation,@pendingId,@invoice,100,0,@tenant,now(),now()),
                   (@failedAllocation,@failedId,@invoice,100,0,@tenant,now(),now());
            """, new
        {
            pendingId = Guid.NewGuid(),
            pendingNumber = $"PEND-{Guid.NewGuid():N}",
            failedId = Guid.NewGuid(),
            failedNumber = $"FAIL-{Guid.NewGuid():N}",
            pendingAllocation = Guid.NewGuid(),
            failedAllocation = Guid.NewGuid(),
            student = fixture.StudentId,
            invoice = fixture.InvoiceId,
            user = Guid.NewGuid(),
            tenant = fixture.TenantId
        });
        var opened = await OpenTenantAsync(fixture.TenantId);
        await using var db = opened.Db;
        var reporting = CreateReportingService(db, opened.Context);

        var today = TenantToday();
        var rows = await reporting.GetPaymentReportAsync(today, today, CancellationToken.None);

        var row = Assert.Single(rows);
        Assert.Equal(await postgres.ReadAsync<string>(
            "SELECT number FROM finance.payments WHERE id=@id", new { id = fixture.PaymentId }), row.PaymentNumber);

        var export = await reporting.BuildPaymentExportAsync(today, today, CancellationToken.None);
        using var workbook = new XLWorkbook(new MemoryStream(export));
        var sheet = workbook.Worksheet("Payments");
        Assert.Equal(2, sheet.LastRowUsed()!.RowNumber());
    }

    [Fact]
    public async Task Payment_report_uses_paid_at_as_the_period_basis()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        await postgres.ExecuteAsync("""
            UPDATE finance.payments
            SET created_at = now() - interval '40 days',
                paid_at = now()
            WHERE id = @id
            """, new { id = fixture.PaymentId });
        var opened = await OpenTenantAsync(fixture.TenantId);
        await using var db = opened.Db;
        var reporting = CreateReportingService(db, opened.Context);

        var today = TenantToday();
        Assert.Single(await reporting.GetPaymentReportAsync(today, today, CancellationToken.None));

        var oldDay = today.AddDays(-40);
        Assert.Empty(await reporting.GetPaymentReportAsync(oldDay, oldDay, CancellationToken.None));
    }

    [Fact]
    public async Task Monthly_finance_attributes_a_reversal_to_the_reversal_month()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        var firstOfCurrentMonth = new DateOnly(TenantToday().Year, TenantToday().Month, 1);
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        var previousMonthLocal = firstOfCurrentMonth.AddMonths(-1).ToDateTime(TimeOnly.MinValue);
        var previousMonthStart = new DateTimeOffset(previousMonthLocal,
            timeZone.GetUtcOffset(previousMonthLocal)).ToUniversalTime();
        await postgres.ExecuteAsync("""
            UPDATE finance.payments
            SET created_at = @paidAt,
                paid_at = @paidAt
            WHERE id = @id
            """, new { id = fixture.PaymentId, paidAt = previousMonthStart });
        var opened = await OpenTenantAsync(fixture.TenantId);
        await using var db = opened.Db;
        var finance = CreateFinanceService(db, opened.Context);
        var reporting = CreateReportingService(db, opened.Context);

        await finance.ReversePaymentAsync(fixture.PaymentId,
            new ReversePaymentRequest("Refund", 40m, "cross-month refund", null), "cross-month-refund-key", CancellationToken.None);

        var rows = await reporting.GetMonthlyFinanceAsync(2, CancellationToken.None);
        var previousMonth = rows[0];
        var currentMonth = rows[1];

        Assert.Equal(100m, previousMonth.GrossCollected);
        Assert.Equal(0m, previousMonth.Reversals);
        Assert.Equal(100m, previousMonth.Collected);
        Assert.Equal(0m, currentMonth.GrossCollected);
        Assert.Equal(40m, currentMonth.Reversals);
        Assert.Equal(-40m, currentMonth.Collected);
    }

    [Fact]
    public async Task Reversal_allocation_lineage_rows_cannot_be_updated_or_deleted()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        await MarkPaidAsync(fixture);
        await postgres.ReversePaymentAsync(fixture);
        var lineageId = await postgres.ReadAsync<Guid>(
            "SELECT id FROM finance.reversal_allocations WHERE tenant_id=@tenant",
            new { tenant = fixture.TenantId });

        var update = await Assert.ThrowsAsync<PostgresException>(() => postgres.ExecuteAsync(
            "UPDATE finance.reversal_allocations SET amount=1 WHERE id=@id", new { id = lineageId }));
        Assert.Equal("55000", update.SqlState);
        Assert.Contains("append-only", update.Message, StringComparison.OrdinalIgnoreCase);

        var delete = await Assert.ThrowsAsync<PostgresException>(() => postgres.ExecuteAsync(
            "DELETE FROM finance.reversal_allocations WHERE id=@id", new { id = lineageId }));
        Assert.Equal("55000", delete.SqlState);
    }

    [Fact]
    public async Task Each_partial_reversal_keeps_its_own_allocation_lineage()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        await MarkPaidAsync(fixture);
        var opened = await OpenTenantAsync(fixture.TenantId);
        await using var db = opened.Db;
        var finance = CreateFinanceService(db, opened.Context);

        await finance.ReversePaymentAsync(fixture.PaymentId,
            new ReversePaymentRequest("Refund", 30m, "first partial", null), "lineage-key-1", CancellationToken.None);
        await finance.ReversePaymentAsync(fixture.PaymentId,
            new ReversePaymentRequest("Refund", 20m, "second partial", null), "lineage-key-2", CancellationToken.None);

        var allocationId = await postgres.ReadAsync<Guid>(
            "SELECT id FROM finance.payment_allocations WHERE payment_id=@id", new { id = fixture.PaymentId });
        var reversalIds = await postgres.QueryAsync<Guid>("""
            SELECT reversal_id
            FROM finance.reversal_allocations
            WHERE tenant_id=@tenant AND payment_allocation_id=@allocation
            ORDER BY amount DESC
            """, new { tenant = fixture.TenantId, allocation = allocationId });
        var amounts = await postgres.QueryAsync<decimal>("""
            SELECT amount
            FROM finance.reversal_allocations
            WHERE tenant_id=@tenant AND payment_allocation_id=@allocation
            ORDER BY amount DESC
            """, new { tenant = fixture.TenantId, allocation = allocationId });

        Assert.Equal(2, reversalIds.Count);
        Assert.Equal(30m, amounts[0]);
        Assert.Equal(20m, amounts[1]);
        Assert.NotEqual(reversalIds[0], reversalIds[1]);
        Assert.Equal(50m, await postgres.ReadAsync<decimal>(
            "SELECT reversed_amount FROM finance.payment_allocations WHERE payment_id=@id",
            new { id = fixture.PaymentId }));
    }

    [Fact]
    public async Task Reversal_rows_cannot_be_updated_or_deleted()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        await MarkPaidAsync(fixture);
        await postgres.ReversePaymentAsync(fixture);
        var reversalId = await postgres.ReadAsync<Guid>(
            "SELECT id FROM finance.reversals WHERE payment_id=@id", new { id = fixture.PaymentId });

        var update = await Assert.ThrowsAsync<PostgresException>(() => postgres.ExecuteAsync(
            "UPDATE finance.reversals SET reason='rewritten' WHERE id=@id", new { id = reversalId }));
        Assert.Equal("55000", update.SqlState);
        Assert.Contains("append-only", update.Message, StringComparison.OrdinalIgnoreCase);

        var delete = await Assert.ThrowsAsync<PostgresException>(() => postgres.ExecuteAsync(
            "DELETE FROM finance.reversals WHERE id=@id", new { id = reversalId }));
        Assert.Equal("55000", delete.SqlState);
        Assert.Contains("append-only", delete.Message, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("integration test reversal", await postgres.ReadAsync<string>(
            "SELECT reason FROM finance.reversals WHERE id=@id", new { id = reversalId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.reversals WHERE id=@id", new { id = reversalId }));
    }

    [Fact]
    public async Task Report_range_rejects_oversized_windows_and_the_maximum_date()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m, PaymentStatus.Completed);
        var opened = await OpenTenantAsync(fixture.TenantId);
        await using var db = opened.Db;
        var reporting = CreateReportingService(db, opened.Context);
        var today = TenantToday();

        var oversized = await Assert.ThrowsAsync<DomainException>(() =>
            reporting.GetPaymentReportAsync(today.AddYears(-2), today, CancellationToken.None));
        Assert.Equal("REPORT_RANGE_TOO_LARGE", oversized.Code);

        var overflow = await Assert.ThrowsAsync<DomainException>(() =>
            reporting.GetPaymentReportAsync(DateOnly.MaxValue, DateOnly.MaxValue, CancellationToken.None));
        Assert.Equal("INVALID_DATE_RANGE", overflow.Code);

        var reversedRange = await Assert.ThrowsAsync<DomainException>(() =>
            reporting.GetPaymentReportAsync(today, today.AddDays(-1), CancellationToken.None));
        Assert.Equal("INVALID_DATE_RANGE", reversedRange.Code);
    }

    [Fact]
    public async Task Report_boundaries_handle_a_midnight_dst_gap()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m, PaymentStatus.Completed);
        // Sao Paulo skipped midnight when DST began on 2018-11-04. The first
        // valid local instant was 01:00 (-02:00), i.e. 03:00 UTC.
        await postgres.ExecuteAsync("""
            UPDATE tenancy.tenants SET time_zone_id='America/Sao_Paulo' WHERE id=@tenant;
            UPDATE finance.payments SET paid_at='2018-11-04T03:00:00Z' WHERE id=@payment;
            """, new { tenant = fixture.TenantId, payment = fixture.PaymentId });
        var opened = await OpenTenantAsync(fixture.TenantId);
        await using var db = opened.Db;
        var reporting = CreateReportingService(db, opened.Context);

        var rows = await reporting.GetPaymentReportAsync(
            new DateOnly(2018, 11, 4), new DateOnly(2018, 11, 4), CancellationToken.None);

        var row = Assert.Single(rows);
        Assert.Equal(10m, row.Amount);
    }

    private Task MarkPaidAsync(PaymentFixture fixture) =>
        postgres.ExecuteAsync(
            "UPDATE finance.payments SET paid_at=now() WHERE id=@id", new { id = fixture.PaymentId });

    // SeedPaymentAsync creates tenants in Africa/Cairo. Reporting windows are
    // tenant-local, so tests must not use the UTC date near local midnight.
    private DateOnly TenantToday()
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(postgres.Clock.UtcNow, timeZone).DateTime);
    }

    private async Task<(EduCoreDbContext Db, TenantContext Context)> OpenTenantAsync(Guid tenantId)
    {
        var context = new TenantContext();
        var userId = Guid.NewGuid();
        context.SetUser(userId, false);
        context.SetTenant(tenantId, 1, []);
        var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            tenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)",
            userId.ToString());
        return (db, context);
    }

    private FinanceService CreateFinanceService(EduCoreDbContext db, TenantContext context) =>
        new(db, context, new AuditWriter(db, postgres.Clock), new OutboxWriter(db, postgres.Clock),
            new EfUnitOfWork(db), new TestPaymentProvider(), new NumberSequence(db, context), postgres.Clock);

    private ReportingService CreateReportingService(EduCoreDbContext db, TenantContext context) =>
        new(db, context, new AuditWriter(db, postgres.Clock), postgres.Clock);
}
