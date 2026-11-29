using System.Text.Json;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Common;
using EduCore.Contracts.Finance;
using EduCore.Contracts.Subscriptions;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Providers;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class SecurityAndFinanceRegressionTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public void Approval_permission_is_owner_only_and_cannot_be_delegated_to_secretary()
    {
        Assert.Contains(PermissionNames.ExamsApprove, PermissionCatalog.ForRole(MembershipRole.Owner));
        Assert.DoesNotContain(PermissionNames.ExamsApprove, PermissionCatalog.ForRole(MembershipRole.Secretary));
        Assert.Contains(PermissionNames.ExamsApprove, PermissionCatalog.Tenant);
        var exception = Assert.Throws<DomainException>(() =>
            PermissionCatalog.Normalize([PermissionNames.ExamsApprove], MembershipRole.Secretary));
        Assert.Equal("INVALID_PERMISSION", exception.Code);
    }

    [Fact]
    public async Task Last_active_owner_cannot_be_demoted_or_removed()
    {
        var tenantId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        var actorId = await SeedUserAsync("last-owner@example.test");
        var actorMembership = await SeedMembershipAsync(tenantId, actorId, "Owner", "Active");

        var opened = await OpenTenantAsync(tenantId, actorId, PermissionCatalog.ForRole(MembershipRole.Owner));
        await using var db = opened.Db;
        var service = CreateAuthService(db, opened.Context);

        var demote = await Assert.ThrowsAsync<DomainException>(() =>
            service.UpdateMembershipAsync(tenantId, actorMembership,
                new UpdateMembershipRequest("Secretary", null, null), actorId, CancellationToken.None));
        Assert.Equal("LAST_OWNER_REQUIRED", demote.Code);

        var remove = await Assert.ThrowsAsync<DomainException>(() =>
            service.UpdateMembershipAsync(tenantId, actorMembership,
                new UpdateMembershipRequest(null, null, "Removed"), actorId, CancellationToken.None));
        Assert.Equal("LAST_OWNER_REQUIRED", remove.Code);

        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.memberships WHERE tenant_id=@tenant AND role='Owner' AND status='Active'",
            new { tenant = tenantId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='membership.updated'",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Concurrent_owner_demotions_cannot_leave_a_tenant_without_an_active_owner()
    {
        var tenantId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        var firstUserId = await SeedUserAsync("concurrent-owner-a@example.test");
        var secondUserId = await SeedUserAsync("concurrent-owner-b@example.test");
        var firstMembership = await SeedMembershipAsync(tenantId, firstUserId, "Owner", "Active");
        var secondMembership = await SeedMembershipAsync(tenantId, secondUserId, "Owner", "Active");

        var firstOpened = await OpenTenantAsync(tenantId, firstUserId, PermissionCatalog.ForRole(MembershipRole.Owner));
        await using var firstDb = firstOpened.Db;
        var secondOpened = await OpenTenantAsync(tenantId, secondUserId, PermissionCatalog.ForRole(MembershipRole.Owner));
        await using var secondDb = secondOpened.Db;

        var firstService = CreateAuthService(firstDb, firstOpened.Context);
        var secondService = CreateAuthService(secondDb, secondOpened.Context);

        var firstTask = firstService.UpdateMembershipAsync(tenantId, secondMembership,
            new UpdateMembershipRequest("Secretary", null, null), firstUserId, CancellationToken.None);
        var secondTask = secondService.UpdateMembershipAsync(tenantId, firstMembership,
            new UpdateMembershipRequest("Secretary", null, null), secondUserId, CancellationToken.None);

        await Assert.ThrowsAnyAsync<DomainException>(() => Task.WhenAll(firstTask, secondTask));

        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.memberships WHERE tenant_id=@tenant AND role='Owner' AND status='Active'",
            new { tenant = tenantId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='membership.updated'",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Role_change_without_permissions_resets_to_role_defaults_and_revokes_sessions()
    {
        var tenantId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        var actorId = await SeedUserAsync("role-change-actor@example.test");
        var targetId = await SeedUserAsync("role-change-target@example.test");
        await SeedMembershipAsync(tenantId, actorId, "Owner", "Active");
        var targetMembership = await SeedMembershipAsync(tenantId, targetId, "Owner", "Active",
            """["exams.approve","finance.write","users.manage"]""");
        var sessionId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO identity.sessions
                (id,user_id,token_hash,active_tenant_id,permissions_version,last_seen_at,expires_at,
                 idle_expires_at,created_at,updated_at)
            VALUES (@id,@user,'role-change-session-hash',@tenant,1,now(),now()+interval '1 day',
                    now()+interval '1 hour',now(),now())
            """, new { id = sessionId, user = targetId, tenant = tenantId });

        var opened = await OpenTenantAsync(tenantId, actorId, PermissionCatalog.ForRole(MembershipRole.Owner));
        await using var db = opened.Db;
        var service = CreateAuthService(db, opened.Context);

        var response = await service.UpdateMembershipAsync(tenantId, targetMembership,
            new UpdateMembershipRequest("Secretary", null, null), actorId, CancellationToken.None);

        Assert.Equal("Secretary", response.Role);
        Assert.Equal(2, response.PermissionsVersion);
        Assert.Equal(PermissionCatalog.ForRole(MembershipRole.Secretary), response.Permissions);
        Assert.DoesNotContain(PermissionNames.ExamsApprove, response.Permissions);
        Assert.DoesNotContain(PermissionNames.UsersManage, response.Permissions);
        Assert.Contains(PermissionNames.FinanceWrite, response.Permissions);
        Assert.DoesNotContain(PermissionNames.ExamsGrade, response.Permissions);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM identity.sessions WHERE id=@id AND revoked_at IS NOT NULL", new { id = sessionId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='membership.updated'",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Exam_approval_requires_the_owner_approval_permission_and_writes_the_audit_once()
    {
        var fixture = await postgres.SeedDraftExamAsync();
        var opened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(),
            PermissionCatalog.ForRole(MembershipRole.Secretary));
        await using var db = opened.Db;
        var service = CreateExamService(db, opened.Context);

        var denied = await Assert.ThrowsAsync<DomainException>(() =>
            service.ApproveAsync(fixture.ExamId, CancellationToken.None));
        Assert.Equal("EXAM_APPROVAL_FORBIDDEN", denied.Code);
        Assert.Equal("Draft", await postgres.ReadAsync<string>(
            "SELECT status FROM exams.exams WHERE id=@id", new { id = fixture.ExamId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='exam.approved'",
            new { tenant = fixture.TenantId }));

        opened.Context.SetTenant(fixture.TenantId, 1, PermissionCatalog.ForRole(MembershipRole.Owner));
        var approved = await service.ApproveAsync(fixture.ExamId, CancellationToken.None);

        Assert.Equal("Approved", approved.Status);
        Assert.Equal(10m, approved.TotalMarks);
        Assert.NotNull(approved.ApprovedAt);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='exam.approved'",
            new { tenant = fixture.TenantId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.outbox_events WHERE tenant_id=@tenant AND event_type='ExamApproved'",
            new { tenant = fixture.TenantId }));
    }

    [Fact]
    public async Task Fresh_database_has_no_application_row_version_columns_and_exposes_xmin()
    {
        Assert.Equal(0L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM information_schema.columns
            WHERE column_name = 'row_version'
              AND ((table_schema = 'finance' AND table_name IN ('payments','invoices'))
                OR (table_schema = 'exams' AND table_name = 'exams')
                OR (table_schema = 'subscriptions' AND table_name = 'tenant_subscriptions'))
            """));

        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        Assert.False(string.IsNullOrWhiteSpace(await postgres.ReadAsync<string>(
            "SELECT xmin::text FROM finance.payments WHERE id=@id", new { id = fixture.PaymentId })));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(xmin) FROM finance.invoices WHERE id=@id", new { id = fixture.InvoiceId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(xmin) FROM exams.exams"));
        Assert.Equal(0L, await postgres.ReadAsync<long>("SELECT count(xmin) FROM subscriptions.tenant_subscriptions"));
    }

    [Fact]
    public async Task Concurrent_payment_requests_with_the_same_idempotency_key_fail_the_duplicate_with_409()
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var provider = new CountingPaymentProvider(delayMilliseconds: 500);
        var request = new CreatePaymentRequest(invoice.StudentId, 100m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);

        var firstOpened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var firstDb = firstOpened.Db;
        var secondOpened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var secondDb = secondOpened.Db;
        var firstService = CreateFinanceService(firstDb, firstOpened.Context, provider);
        var secondService = CreateFinanceService(secondDb, secondOpened.Context, provider);

        var firstTask = firstService.CreatePaymentAsync(request, "same-idempotency-key", CancellationToken.None);
        await provider.Started.Task;
        var duplicate = await Assert.ThrowsAsync<DomainException>(() =>
            secondService.CreatePaymentAsync(request, "same-idempotency-key", CancellationToken.None));
        Assert.Equal("IDEMPOTENCY_IN_PROGRESS", duplicate.Code);
        var result = await firstTask;

        Assert.Equal(1, provider.CheckoutCalls);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payments WHERE tenant_id=@tenant AND idempotency_key='same-idempotency-key'",
            new { tenant = invoice.TenantId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payment_attempts WHERE tenant_id=@tenant AND payment_id=@payment",
            new { tenant = invoice.TenantId, payment = result.Id }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='payment.created'",
            new { tenant = invoice.TenantId }));
        Assert.Equal("Completed", await postgres.ReadAsync<string>(
            "SELECT status FROM platform.idempotency_records WHERE tenant_id=@tenant AND key='same-idempotency-key'",
            new { tenant = invoice.TenantId }));
    }

    [Fact]
    public async Task Completed_payment_retry_returns_the_stored_outcome_and_keeps_the_seven_day_record()
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var provider = new CountingPaymentProvider();
        var request = new CreatePaymentRequest(invoice.StudentId, 100m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);

        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, provider);

        var first = await service.CreatePaymentAsync(request, "completed-idempotency-key", CancellationToken.None);
        var retry = await service.CreatePaymentAsync(request, "completed-idempotency-key", CancellationToken.None);

        Assert.Equal(first.Id, retry.Id);
        Assert.Equal(1, provider.CheckoutCalls);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.idempotency_records WHERE tenant_id=@tenant AND key='completed-idempotency-key' AND status='Completed' AND response_json IS NOT NULL AND response_status_code=201 AND expires_at > now() + interval '6 days'",
            new { tenant = invoice.TenantId }));
    }

    [Fact]
    public async Task Reusing_a_completed_idempotency_key_for_a_different_request_is_rejected()
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var provider = new CountingPaymentProvider();
        var firstRequest = new CreatePaymentRequest(invoice.StudentId, 100m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);
        var differentRequest = new CreatePaymentRequest(invoice.StudentId, 50m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 50m)], null);

        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, provider);

        await service.CreatePaymentAsync(firstRequest, "reused-idempotency-key", CancellationToken.None);
        var reused = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreatePaymentAsync(differentRequest, "reused-idempotency-key", CancellationToken.None));

        Assert.Equal("IDEMPOTENCY_KEY_REUSED", reused.Code);
        Assert.Equal(1, provider.CheckoutCalls);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payments WHERE tenant_id=@tenant",
            new { tenant = invoice.TenantId }));
    }

    [Fact]
    public async Task Concurrent_receipt_requests_create_one_receipt_and_one_audit_record()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        var provider = new TestPaymentProvider();

        var firstOpened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(), []);
        await using var firstDb = firstOpened.Db;
        var secondOpened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(), []);
        await using var secondDb = secondOpened.Db;
        var firstService = CreateFinanceService(firstDb, firstOpened.Context, provider);
        var secondService = CreateFinanceService(secondDb, secondOpened.Context, provider);

        var firstTask = firstService.CreateReceiptAsync(fixture.PaymentId, CancellationToken.None);
        var secondTask = secondService.CreateReceiptAsync(fixture.PaymentId, CancellationToken.None);
        var results = await Task.WhenAll(firstTask, secondTask);

        Assert.Equal(results[0].Id, results[1].Id);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.receipts WHERE tenant_id=@tenant AND payment_id=@payment",
            new { tenant = fixture.TenantId, payment = fixture.PaymentId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='receipt.issued'",
            new { tenant = fixture.TenantId }));
    }

    [Fact]
    public async Task Voiding_an_invoice_fails_closed_while_an_online_payment_is_pending()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Pending);
        var opened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, new TestPaymentProvider());

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.VoidInvoiceAsync(fixture.InvoiceId, CancellationToken.None));
        Assert.Equal("INVOICE_HAS_PENDING_PAYMENTS", rejected.Code);
        Assert.Equal("Issued", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.invoices WHERE id=@id", new { id = fixture.InvoiceId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='invoice.voided'",
            new { tenant = fixture.TenantId }));

        await postgres.ExecuteAsync("UPDATE finance.payments SET status='Failed' WHERE id=@id",
            new { id = fixture.PaymentId });
        var voided = await service.VoidInvoiceAsync(fixture.InvoiceId, CancellationToken.None);

        Assert.Equal("Void", voided.Status);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='invoice.voided'",
            new { tenant = fixture.TenantId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.outbox_events WHERE tenant_id=@tenant AND event_type='InvoiceVoided'",
            new { tenant = fixture.TenantId }));
    }

    [Theory]
    [InlineData("999")]
    [InlineData("-1")]
    [InlineData("Cash,Cash")]
    [InlineData("Online,Online")]
    public async Task Undefined_payment_method_is_rejected_before_any_payment_side_effect(string method)
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var provider = new CountingPaymentProvider();
        var request = new CreatePaymentRequest(invoice.StudentId, 100m, method,
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);
        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, provider);

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreatePaymentAsync(request, $"undefined-method-{method}", CancellationToken.None));

        Assert.Equal("INVALID_ENUM", rejected.Code);
        Assert.Equal(0, provider.CheckoutCalls);
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payments WHERE tenant_id=@tenant", new { tenant = invoice.TenantId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payment_allocations WHERE tenant_id=@tenant", new { tenant = invoice.TenantId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payment_attempts WHERE tenant_id=@tenant", new { tenant = invoice.TenantId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.idempotency_records WHERE tenant_id=@tenant", new { tenant = invoice.TenantId }));
        Assert.Equal(0m, await postgres.ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", new { id = invoice.InvoiceId }));
    }

    [Fact]
    public async Task Expired_idempotency_record_fails_closed_instead_of_replaying_the_payment()
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var provider = new CountingPaymentProvider();
        var request = new CreatePaymentRequest(invoice.StudentId, 100m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);
        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, provider);

        await service.CreatePaymentAsync(request, "expired-idempotency-key", CancellationToken.None);
        await postgres.ExecuteAsync(
            "UPDATE platform.idempotency_records SET expires_at=now()-interval '1 second' WHERE tenant_id=@tenant AND key=@key",
            new { tenant = invoice.TenantId, key = "expired-idempotency-key" });
        db.ChangeTracker.Clear();

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreatePaymentAsync(request, "expired-idempotency-key", CancellationToken.None));

        Assert.Equal("IDEMPOTENCY_KEY_EXPIRED", rejected.Code);
        Assert.Equal(1, provider.CheckoutCalls);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payments WHERE tenant_id=@tenant AND idempotency_key='expired-idempotency-key'",
            new { tenant = invoice.TenantId }));
    }

    [Fact]
    public async Task Missing_idempotency_record_for_an_existing_payment_fails_closed()
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var provider = new CountingPaymentProvider();
        var request = new CreatePaymentRequest(invoice.StudentId, 100m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);
        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, provider);

        await service.CreatePaymentAsync(request, "cleaned-idempotency-key", CancellationToken.None);
        await postgres.ExecuteAsync(
            "DELETE FROM platform.idempotency_records WHERE tenant_id=@tenant AND key=@key",
            new { tenant = invoice.TenantId, key = "cleaned-idempotency-key" });
        db.ChangeTracker.Clear();

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreatePaymentAsync(request, "cleaned-idempotency-key", CancellationToken.None));

        Assert.Equal("IDEMPOTENCY_KEY_EXPIRED", rejected.Code);
        Assert.Equal(1, provider.CheckoutCalls);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payments WHERE tenant_id=@tenant AND idempotency_key='cleaned-idempotency-key'",
            new { tenant = invoice.TenantId }));
    }

    [Fact]
    public async Task Provider_io_does_not_hold_accounting_row_locks()
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var provider = new CountingPaymentProvider(delayMilliseconds: 1500);
        var request = new CreatePaymentRequest(invoice.StudentId, 100m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);
        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, provider);

        var createTask = service.CreatePaymentAsync(request, "provider-io-lock-key", CancellationToken.None);
        await provider.Started.Task;

        // The claim transaction must persist the payment and its attempt before
        // provider I/O, so a crash during checkout leaves a durable record that
        // can be reconciled instead of a payment with no provider mapping.
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payment_attempts WHERE tenant_id=@tenant AND payment_id=" +
            "(SELECT id FROM finance.payments WHERE idempotency_key='provider-io-lock-key')",
            new { tenant = invoice.TenantId }));
        Assert.Equal("Pending", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.payment_attempts WHERE payment_id=" +
            "(SELECT id FROM finance.payments WHERE idempotency_key='provider-io-lock-key')"));

        await using var connection = new NpgsqlConnection(postgres.AdminConnectionString);
        await connection.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        Assert.NotNull(await LockRowAsync(connection, tx,
            "SELECT id::text FROM finance.invoices WHERE id=@id FOR UPDATE NOWAIT", invoice.InvoiceId));
        Assert.NotNull(await LockRowAsync(connection, tx,
            "SELECT id::text FROM finance.payments WHERE idempotency_key='provider-io-lock-key' FOR UPDATE NOWAIT",
            Guid.Empty));
        await tx.RollbackAsync();

        var created = await createTask;
        Assert.Equal("https://checkout.test/" + created.Id.ToString("N"), created.CheckoutUrl);
    }

    [Fact]
    public async Task A_pending_online_checkout_reserves_the_invoice_balance()
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var provider = new CountingPaymentProvider(delayMilliseconds: 0);
        var request = new CreatePaymentRequest(invoice.StudentId, 100m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);

        var first = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var firstDb = first.Db;
        var firstService = CreateFinanceService(firstDb, first.Context, provider);
        await firstService.CreatePaymentAsync(request, "reservation-key-1", CancellationToken.None);

        var second = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var secondDb = second.Db;
        var secondService = CreateFinanceService(secondDb, second.Context, provider);
        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            secondService.CreatePaymentAsync(request, "reservation-key-2", CancellationToken.None));

        Assert.Equal("PAYMENT_OVERPAYMENT", rejected.Code);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payments WHERE tenant_id=@tenant AND method='Online'",
            new { tenant = invoice.TenantId }));
        Assert.Equal(0m, await postgres.ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", new { id = invoice.InvoiceId }));
    }

    [Theory]
    [InlineData(false, "PAYMENT_PROVIDER_ERROR", 502)]
    [InlineData(true, "PAYMENT_PROVIDER_TIMEOUT", 504)]
    public async Task Provider_failure_is_recorded_and_a_retry_does_not_call_the_provider_again(
        bool timeout, string expectedCode, int expectedStatus)
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        Exception failure = timeout
            ? new TimeoutException("simulated timeout")
            : new InvalidOperationException("simulated provider outage");
        var provider = new ThrowingPaymentProvider(failure);
        var request = new CreatePaymentRequest(invoice.StudentId, 100m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);
        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, provider);
        var key = timeout ? "provider-timeout-key" : "provider-error-key";

        var first = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreatePaymentAsync(request, key, CancellationToken.None));
        Assert.Equal(expectedCode, first.Code);
        Assert.Equal(1, provider.CheckoutCalls);
        Assert.Equal("Failed", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.payments WHERE tenant_id=@tenant AND idempotency_key=@key",
            new { tenant = invoice.TenantId, key }));
        Assert.Equal(expectedStatus, await postgres.ReadAsync<int>(
            "SELECT response_status_code FROM platform.idempotency_records WHERE tenant_id=@tenant AND key=@key",
            new { tenant = invoice.TenantId, key }));
        Assert.Equal(0m, await postgres.ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", new { id = invoice.InvoiceId }));

        db.ChangeTracker.Clear();
        var replay = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreatePaymentAsync(request, key, CancellationToken.None));
        Assert.Equal(expectedCode, replay.Code);
        Assert.Equal(1, provider.CheckoutCalls);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payments WHERE tenant_id=@tenant AND idempotency_key=@key",
            new { tenant = invoice.TenantId, key }));
    }

    [Fact]
    public async Task Reversal_requires_an_idempotency_key_and_replays_instead_of_double_reversing()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        var opened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, new CountingPaymentProvider(0));
        var request = new ReversePaymentRequest("Refund", 40m, "client retry", null);

        var missing = await Assert.ThrowsAsync<DomainException>(() =>
            service.ReversePaymentAsync(fixture.PaymentId, request, string.Empty, CancellationToken.None));
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", missing.Code);
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.reversals WHERE payment_id=@id", new { id = fixture.PaymentId }));

        var first = await service.ReversePaymentAsync(fixture.PaymentId, request, "reversal-key-1", CancellationToken.None);
        var second = await service.ReversePaymentAsync(fixture.PaymentId, request, "reversal-key-1", CancellationToken.None);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(60m, second.Amount);
        Assert.Equal(60m, Assert.Single(second.Allocations).Amount);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.reversals WHERE payment_id=@id", new { id = fixture.PaymentId }));
        Assert.Equal(40m, await postgres.ReadAsync<decimal>(
            "SELECT reversed_amount FROM finance.payment_allocations WHERE payment_id=@id", new { id = fixture.PaymentId }));
    }

    [Fact]
    public async Task Reversal_replay_after_idempotency_cleanup_fails_closed()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        var opened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, new CountingPaymentProvider(0));
        var request = new ReversePaymentRequest("Refund", 40m, "expired retry", null);
        await service.ReversePaymentAsync(fixture.PaymentId, request, "reversal-expired-key", CancellationToken.None);

        await postgres.ExecuteAsync(
            "DELETE FROM platform.idempotency_records WHERE tenant_id=@tenant AND key='reversal-expired-key'",
            new { tenant = fixture.TenantId });

        var retry = await Assert.ThrowsAsync<DomainException>(() =>
            service.ReversePaymentAsync(fixture.PaymentId, request, "reversal-expired-key", CancellationToken.None));
        Assert.Equal("IDEMPOTENCY_KEY_EXPIRED", retry.Code);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.reversals WHERE payment_id=@id", new { id = fixture.PaymentId }));
        Assert.Equal(40m, await postgres.ReadAsync<decimal>(
            "SELECT reversed_amount FROM finance.payment_allocations WHERE payment_id=@id", new { id = fixture.PaymentId }));
    }

    [Fact]
    public async Task Platform_operator_status_does_not_bypass_tenant_exam_approval_permission()
    {
        var fixture = await postgres.SeedDraftExamAsync();
        var operatorUserId = await SeedUserAsync($"operator-{Guid.NewGuid():N}@example.test");
        await SeedMembershipAsync(fixture.TenantId, operatorUserId, "Secretary", "Active");
        var opened = await OpenTenantAsync(fixture.TenantId, operatorUserId, []);
        opened.Context.SetUser(operatorUserId, isPlatformOperator: true);
        await using var db = opened.Db;
        var service = CreateExamService(db, opened.Context);

        var denied = await Assert.ThrowsAsync<DomainException>(() =>
            service.ApproveAsync(fixture.ExamId, CancellationToken.None));

        Assert.Equal("EXAM_APPROVAL_FORBIDDEN", denied.Code);
        Assert.Equal("Draft", await postgres.ReadAsync<string>(
            "SELECT status FROM exams.exams WHERE id=@id", new { id = fixture.ExamId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='exam.approved'",
            new { tenant = fixture.TenantId }));
    }

    [Fact]
    public async Task Password_reset_token_and_audit_are_committed_before_a_failing_email_provider_runs()
    {
        var email = "reset-owner@example.test";
        await SeedUserAsync(email);
        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context, new ThrowingEmailProvider());

        await service.RequestPasswordResetAsync(email, CancellationToken.None);

        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM identity.password_reset_tokens WHERE user_id=(SELECT id FROM identity.users WHERE normalized_email=@email)",
            new { email }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE action='auth.password.reset_requested' AND actor_user_id=(SELECT id FROM identity.users WHERE normalized_email=@email)",
            new { email }));
    }

    [Fact]
    public async Task Invitation_and_audit_are_committed_before_a_failing_email_provider_runs()
    {
        var tenantId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        var ownerId = await SeedUserAsync("inviting-owner@example.test");
        await SeedMembershipAsync(tenantId, ownerId, "Owner", "Active");

        var opened = await OpenTenantAsync(tenantId, ownerId, PermissionCatalog.ForRole(MembershipRole.Owner));
        await using var db = opened.Db;
        var service = CreateAuthService(db, opened.Context, new ThrowingEmailProvider());

        var invitation = await service.CreateInvitationAsync(tenantId,
            new CreateInvitationRequest("new-secretary@example.test", "New Secretary", "Secretary", null),
            ownerId, true, CancellationToken.None);

        Assert.NotNull(invitation.DevelopmentToken);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.invitations WHERE tenant_id=@tenant AND normalized_email='new-secretary@example.test'",
            new { tenant = tenantId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='auth.invitation.created'",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Overprecise_money_is_rejected_before_any_financial_side_effect()
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, new CountingPaymentProvider(0));

        var payment = await Assert.ThrowsAsync<DomainException>(() => service.CreatePaymentAsync(
            new CreatePaymentRequest(invoice.StudentId, 100.001m, "Cash",
                [new AllocationRequest(invoice.InvoiceId, 100.001m)], null),
            "overprecise-payment", CancellationToken.None));
        Assert.Equal("INVALID_AMOUNT_SCALE", payment.Code);

        var allocation = await Assert.ThrowsAsync<DomainException>(() => service.CreatePaymentAsync(
            new CreatePaymentRequest(invoice.StudentId, 100m, "Cash",
                [new AllocationRequest(invoice.InvoiceId, 100.001m)], null),
            "overprecise-allocation", CancellationToken.None));
        Assert.Equal("INVALID_AMOUNT_SCALE", allocation.Code);

        var expense = await Assert.ThrowsAsync<DomainException>(() => service.CreateExpenseAsync(
            new CreateExpenseRequest("Rent", null, DateOnly.FromDateTime(postgres.Clock.UtcNow.UtcDateTime), 10.001m, null),
            CancellationToken.None));
        Assert.Equal("INVALID_AMOUNT_SCALE", expense.Code);

        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.payments WHERE tenant_id=@tenant", new { tenant = invoice.TenantId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.expenses WHERE tenant_id=@tenant", new { tenant = invoice.TenantId }));
    }

    [Fact]
    public async Task Reversal_rejects_an_overprecise_amount_before_mutating_the_ledger()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        var opened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, new CountingPaymentProvider(0));

        var rejected = await Assert.ThrowsAsync<DomainException>(() => service.ReversePaymentAsync(
            fixture.PaymentId, new ReversePaymentRequest("Refund", 10.001m, "overprecise", null),
            "overprecise-reversal", CancellationToken.None));

        Assert.Equal("INVALID_AMOUNT_SCALE", rejected.Code);
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.reversals WHERE payment_id=@id", new { id = fixture.PaymentId }));
        Assert.Equal(0m, await postgres.ReadAsync<decimal>(
            "SELECT reversed_amount FROM finance.payment_allocations WHERE payment_id=@id",
            new { id = fixture.PaymentId }));
    }

    [Fact]
    public async Task Reversal_recomputes_paid_amount_from_allocations_and_audits_existing_drift()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        // Simulate a cache left stale by an older write path.
        await postgres.ExecuteAsync(
            "UPDATE finance.invoices SET paid_amount=0 WHERE id=@id", new { id = fixture.InvoiceId });
        var opened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, new CountingPaymentProvider(0));

        await service.ReversePaymentAsync(fixture.PaymentId,
            new ReversePaymentRequest("Refund", 30m, "drift correction", null),
            "drift-reversal-key", CancellationToken.None);

        Assert.Equal(70m, await postgres.ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", new { id = fixture.InvoiceId }));
        Assert.Equal("PartiallyPaid", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.invoices WHERE id=@id", new { id = fixture.InvoiceId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM platform.audit_logs
            WHERE tenant_id=@tenant AND entity_id=@invoice AND action='invoice.paid_amount.drift_corrected'
            """, new { tenant = fixture.TenantId, invoice = fixture.InvoiceId }));
    }

    [Fact]
    public async Task Receipt_after_a_partial_reversal_snapshots_gross_reversed_and_net_amounts()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        var opened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, new CountingPaymentProvider(0));

        await service.ReversePaymentAsync(fixture.PaymentId,
            new ReversePaymentRequest("Refund", 40m, "partial receipt", null),
            "receipt-partial-key", CancellationToken.None);
        var receipt = await service.CreateReceiptAsync(fixture.PaymentId, CancellationToken.None);

        using var snapshot = JsonDocument.Parse(receipt.SnapshotJson);
        var payment = snapshot.RootElement.GetProperty("payment");
        Assert.Equal(100m, payment.GetProperty("grossAmount").GetDecimal());
        Assert.Equal(40m, payment.GetProperty("reversedAmount").GetDecimal());
        Assert.Equal(60m, payment.GetProperty("netAmount").GetDecimal());
        Assert.Equal("PartiallyReversed", payment.GetProperty("reversalWatermark").GetString());
    }

    [Fact]
    public async Task Receipt_is_rejected_after_a_full_reversal()
    {
        var fixture = await postgres.SeedPaymentAsync(100m, 100m, PaymentStatus.Completed);
        var opened = await OpenTenantAsync(fixture.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, new CountingPaymentProvider(0));

        await service.ReversePaymentAsync(fixture.PaymentId,
            new ReversePaymentRequest("Refund", 100m, "full receipt reversal", null),
            "receipt-full-key", CancellationToken.None);
        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreateReceiptAsync(fixture.PaymentId, CancellationToken.None));

        Assert.Equal("PAYMENT_FULLY_REVERSED", rejected.Code);
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM finance.receipts WHERE payment_id=@id", new { id = fixture.PaymentId }));
    }

    [Fact]
    public async Task Abandoned_in_progress_online_checkout_is_resumed_instead_of_returning_409()
    {
        var invoice = await postgres.SeedInvoiceAsync(100m);
        var request = new CreatePaymentRequest(invoice.StudentId, 100m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 100m)], null);
        var requestHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web)))))
            .ToLowerInvariant();
        var paymentId = Guid.NewGuid();
        var attemptId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        const string key = "resume-after-crash-key";

        await postgres.ExecuteAsync("""
            INSERT INTO finance.payments
                (id,number,student_id,amount,currency,method,source,status,provider,idempotency_key,
                 recorded_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,'PAY-RESUME',@student,100,'EGP','Online','Provider','Pending','CountingProvider',@key,
                    @user,@tenant,@now,@now)
            """, new
        {
            id = paymentId,
            student = invoice.StudentId,
            key,
            user = Guid.NewGuid(),
            tenant = invoice.TenantId,
            now
        });
        await postgres.ExecuteAsync("""
            INSERT INTO finance.payment_allocations
                (id,payment_id,invoice_id,amount,reversed_amount,tenant_id,created_at,updated_at)
            VALUES (@id,@payment,@invoice,100,0,@tenant,@now,@now)
            """, new
        {
            id = Guid.NewGuid(),
            payment = paymentId,
            invoice = invoice.InvoiceId,
            tenant = invoice.TenantId,
            now
        });
        await postgres.ExecuteAsync("""
            INSERT INTO finance.payment_attempts
                (id,payment_id,provider,provider_order_id,amount,currency,status,response_json,tenant_id,created_at,updated_at)
            VALUES (@id,@payment,'CountingProvider',@order,100,'EGP','Pending',CAST(@json AS jsonb),@tenant,@now,@now)
            """, new
        {
            id = attemptId,
            payment = paymentId,
            order = $"pending:{paymentId:N}",
            json = JsonSerializer.Serialize(new { clientReference = paymentId.ToString("N") }),
            tenant = invoice.TenantId,
            now
        });
        await postgres.ExecuteAsync("""
            INSERT INTO platform.idempotency_records
                (id,key,endpoint,request_hash,status,created_at,expires_at,tenant_id)
            VALUES (@id,@key,'finance.payments.create',@hash,'InProgress',@now,@exp,@tenant)
            """, new
        {
            id = Guid.NewGuid(),
            key,
            hash = requestHash,
            now,
            exp = now.AddDays(7),
            tenant = invoice.TenantId
        });

        var provider = new CountingPaymentProvider(0);
        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, provider);

        var resumed = await service.CreatePaymentAsync(request, key, CancellationToken.None);

        Assert.Equal(paymentId, resumed.Id);
        Assert.Equal(1, provider.CheckoutCalls);
        Assert.False(string.IsNullOrWhiteSpace(resumed.CheckoutUrl));
        Assert.Equal("Completed", await postgres.ReadAsync<string>(
            "SELECT status FROM platform.idempotency_records WHERE tenant_id=@tenant AND key=@key",
            new { tenant = invoice.TenantId, key }));
        Assert.DoesNotContain("pending:", await postgres.ReadAsync<string>(
            "SELECT provider_order_id FROM finance.payment_attempts WHERE id=@id",
            new { id = attemptId }), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fake_payment_provider_supports_checkout_webhook_duplicate_and_reversal()
    {
        var invoice = await postgres.SeedInvoiceAsync(80m);
        var provider = new FakePaymentProvider(NullLogger<FakePaymentProvider>.Instance);
        var request = new CreatePaymentRequest(invoice.StudentId, 80m, "Online",
            [new AllocationRequest(invoice.InvoiceId, 80m)], null);
        var opened = await OpenTenantAsync(invoice.TenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateFinanceService(db, opened.Context, provider);

        var checkout = await service.CreatePaymentAsync(request, "fake-checkout-key", CancellationToken.None);
        Assert.StartsWith("https://payments.local.test/checkout/", checkout.CheckoutUrl);

        var orderId = checkout.CheckoutUrl!.Split('/').Last();
        Assert.StartsWith("fake-", orderId, StringComparison.Ordinal);
        var body = JsonSerializer.Serialize(new
        {
            eventId = "evt-fake-1",
            orderId,
            amount = 80m,
            currency = "EGP",
            success = true
        });
        var first = await service.ProcessWebhookAsync(FakePaymentProvider.ProviderName, body, "fake", CancellationToken.None);
        var duplicate = await service.ProcessWebhookAsync(FakePaymentProvider.ProviderName, body, "fake", CancellationToken.None);
        Assert.Equal(first.PaymentId, duplicate.PaymentId);
        Assert.Equal("Completed", await postgres.ReadAsync<string>(
            "SELECT status FROM finance.payments WHERE id=@id", new { id = checkout.Id }));
        Assert.Equal(80m, await postgres.ReadAsync<decimal>(
            "SELECT paid_amount FROM finance.invoices WHERE id=@id", new { id = invoice.InvoiceId }));

        var reversed = await service.ReversePaymentAsync(checkout.Id,
            new ReversePaymentRequest("Refund", 30m, "fake reversal", null),
            "fake-reversal-key", CancellationToken.None);
        Assert.Equal(50m, reversed.Amount);
    }

    [Fact]
    public void Explicit_permission_lists_are_fail_closed_and_unknown_names_are_rejected()
    {
        var defaults = PermissionCatalog.Normalize(null, MembershipRole.Secretary);
        Assert.DoesNotContain(PermissionNames.StudentsRead, defaults);
        Assert.DoesNotContain(PermissionNames.StudentsRosterRead, defaults);
        Assert.Contains(PermissionNames.FinanceRead, defaults);
        Assert.Contains(PermissionNames.FinanceWrite, defaults);

        Assert.Empty(PermissionCatalog.Normalize([], MembershipRole.Owner));

        var rejected = Assert.Throws<DomainException>(() =>
            PermissionCatalog.Normalize([PermissionNames.StudentsRead, "platform.everything"], MembershipRole.Owner));
        Assert.Equal("INVALID_PERMISSION", rejected.Code);
    }

    private async Task SeedTenantAsync(Guid tenantId) =>
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,
                 academic_year_start_day,created_at,updated_at)
            VALUES (@id,'Security Test',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,now(),now())
            """, new { id = tenantId, slug = $"s{tenantId:N}"[..12] });

    private async Task<Guid> SeedUserAsync(string email)
    {
        var userId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,full_name,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,'Security Test User','Active',true,0,now(),now())
            """, new { id = userId, email = email.ToLowerInvariant() });
        return userId;
    }

    private async Task<Guid> SeedMembershipAsync(Guid tenantId, Guid userId, string role, string status,
        string permissionsJson = "[]")
    {
        var membershipId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@id,@user,@role,@status,1,CAST(@permissions AS jsonb),now(),@tenant,now(),now())
            """, new
        {
            id = membershipId,
            user = userId,
            role,
            status,
            permissions = permissionsJson,
            tenant = tenantId
        });
        return membershipId;
    }

    private async Task<(EduCoreDbContext Db, TenantContext Context)> OpenTenantAsync(
        Guid tenantId,
        Guid userId,
        IReadOnlyCollection<string> permissions)
    {
        var context = new TenantContext();
        context.SetUser(userId, false);
        context.SetTenant(tenantId, 1, permissions);
        var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            tenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)",
            userId.ToString());
        return (db, context);
    }

    private AuthService CreateAuthService(EduCoreDbContext db, TenantContext context, IEmailProvider? email = null)
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AuthOptions());
        var webAuthnOptions = Microsoft.Extensions.Options.Options.Create(new WebAuthnOptions { BypassForDevelopment = true });
        return new AuthService(db, options, webAuthnOptions, postgres.Clock, new PasswordService(), new OpaqueTokenService(),
            new JwtAccessTokenService(options),
            new PasswordPolicy(options), email ?? new RecordingEmailProvider(), new AuditWriter(db, postgres.Clock),
            new AllowedSubscriptionService(), context, CreateWebAuthnCeremony(webAuthnOptions), NullLogger<AuthService>.Instance);
    }

    private static WebAuthnCeremony CreateWebAuthnCeremony(
        Microsoft.Extensions.Options.IOptions<WebAuthnOptions> webAuthnOptions) =>
        new(CreateFido2(webAuthnOptions.Value), webAuthnOptions);

    private static Fido2NetLib.IFido2 CreateFido2(WebAuthnOptions options) =>
        new Fido2NetLib.Fido2(new Fido2NetLib.Fido2Configuration
        {
            ServerDomain = options.ServerDomain,
            ServerName = options.ServerName,
            Origins = options.Origins.ToHashSet(),
            TimestampDriftTolerance = 300_000
        });

    private ExamService CreateExamService(EduCoreDbContext db, TenantContext context) =>
        new(db, context, new AuditWriter(db, postgres.Clock), new OutboxWriter(db, postgres.Clock),
            new BackgroundJobQueue(db, postgres.Clock), new EfUnitOfWork(db),
            new AiQuotaService(db, new AllowedSubscriptionService(), context, postgres.Clock), new OpaqueTokenService(),
            Microsoft.Extensions.Options.Options.Create(new PlatformOptions()), postgres.Clock);

    private FinanceService CreateFinanceService(EduCoreDbContext db, TenantContext context, IPaymentProvider provider) =>
        new(db, context, new AuditWriter(db, postgres.Clock), new OutboxWriter(db, postgres.Clock),
            new EfUnitOfWork(db), provider, new NumberSequence(db, context), postgres.Clock);

    private static async Task<string?> LockRowAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string sql,
        Guid id)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        if (id != Guid.Empty)
        {
            command.Parameters.AddWithValue("id", id);
        }

        return (string?)await command.ExecuteScalarAsync();
    }

    private sealed class RecordingEmailProvider : IEmailProvider
    {
        public string Name => "test";
        public bool IsConfigured => true;
        public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody,
            CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderSendResult(true, true, Guid.NewGuid().ToString("N"), null));
    }

    private sealed class ThrowingEmailProvider : IEmailProvider
    {
        public string Name => "test";
        public bool IsConfigured => true;
        public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Simulated email provider failure.");
    }

    private sealed class CountingPaymentProvider : IPaymentProvider
    {
        private readonly int _delayMilliseconds;
        private int _checkoutCalls;

        public CountingPaymentProvider(int delayMilliseconds = 100) => _delayMilliseconds = delayMilliseconds;

        public string Name => "CountingProvider";
        public bool IsConfigured => true;
        public int CheckoutCalls => Volatile.Read(ref _checkoutCalls);
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<PaymentCheckoutResult> CreateCheckoutAsync(PaymentCheckoutRequest request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _checkoutCalls);
            Started.TrySetResult(true);
            await Task.Delay(_delayMilliseconds, cancellationToken);
            return new PaymentCheckoutResult(Name, Guid.NewGuid().ToString("N"),
                $"https://checkout.test/{request.PaymentId:N}", DateTimeOffset.UtcNow.AddMinutes(30));
        }

        public Task<PaymentWebhookResult> VerifyWebhookAsync(string rawBody, string? signature,
            CancellationToken cancellationToken) => throw new NotImplementedException();

        public Task<ProviderPaymentStatus> GetStatusAsync(string providerOrderId,
            CancellationToken cancellationToken) => throw new NotImplementedException();
    }

    private sealed class ThrowingPaymentProvider(Exception failure) : IPaymentProvider
    {
        private int _checkoutCalls;

        public string Name => "ThrowingProvider";
        public bool IsConfigured => true;
        public int CheckoutCalls => Volatile.Read(ref _checkoutCalls);

        public Task<PaymentCheckoutResult> CreateCheckoutAsync(PaymentCheckoutRequest request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _checkoutCalls);
            throw failure;
        }

        public Task<PaymentWebhookResult> VerifyWebhookAsync(string rawBody, string? signature,
            CancellationToken cancellationToken) => throw new NotImplementedException();

        public Task<ProviderPaymentStatus> GetStatusAsync(string providerOrderId,
            CancellationToken cancellationToken) => throw new NotImplementedException();
    }

    private sealed class AllowedSubscriptionService : ISubscriptionService
    {
        public Task EnsureNewPaidOperationAllowedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStudentCapacityAsync(int additionalStudents, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStaffCapacityAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlanResponse>>([]);
        public Task<SubscriptionResponse?> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult<SubscriptionResponse?>(null);
        public Task<SubscriptionResponse> ChangeForTenantAsync(Guid tenantId, ChangeSubscriptionRequest request,
            Guid actorUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<SubscriptionResponse> EvaluateCurrentTenantAsync(CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }
}
