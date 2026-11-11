using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Common;
using EduCore.Contracts.Finance;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Finance;
using EduCore.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace EduCore.Infrastructure.Services;

public sealed class FinanceService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork,
    IPaymentProvider paymentProvider,
    NumberSequence sequences,
    IClock clock) : IFinanceService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const string PaymentIdempotencyEndpoint = "finance.payments.create";
    private const string ReversalIdempotencyEndpoint = "finance.payments.reverse";

    public async Task<PagedResult<InvoiceResponse>> ListInvoicesAsync(string? cursor, int limit, string? status, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 100);
        var page = PageCursor.Decode(cursor);
        var query = db.Invoices.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status))
        {
            var parsed = EnumValues.ParseRequired<InvoiceStatus>(status);
            query = query.Where(x => x.Status == parsed);
        }
        if (page is { } p)
        {
            query = query.Where(x => x.CreatedAt < p.CreatedAt || (x.CreatedAt == p.CreatedAt && x.Id.CompareTo(p.Id) < 0));
        }

        var rows = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        var invoices = rows.Take(limit).ToList();
        var ids = invoices.Select(x => x.Id).ToList();
        var lines = await db.InvoiceLines.AsNoTracking().Where(x => ids.Contains(x.InvoiceId)).OrderBy(x => x.SortOrder).ToListAsync(cancellationToken);
        var byInvoice = lines.GroupBy(x => x.InvoiceId).ToDictionary(x => x.Key, x => x.ToList());
        var names = await StudentNamesAsync(invoices.Where(x => x.StudentId is not null).Select(x => x.StudentId!.Value), cancellationToken);
        var next = hasMore && invoices.Count > 0 ? PageCursor.Encode(invoices[^1].CreatedAt, invoices[^1].Id) : null;

        return new PagedResult<InvoiceResponse>(
            invoices.Select(x => ToResponse(x, x.StudentId is { } id ? names.GetValueOrDefault(id) : null, byInvoice.GetValueOrDefault(x.Id, []))).ToList(),
            next);
    }

    public async Task<InvoiceResponse> GetInvoiceAsync(Guid id, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("INVOICE_NOT_FOUND", "Invoice not found.");
        var lines = await db.InvoiceLines.AsNoTracking().Where(x => x.InvoiceId == id).OrderBy(x => x.SortOrder).ToListAsync(cancellationToken);
        var names = invoice.StudentId is { } studentId ? await StudentNamesAsync([studentId], cancellationToken) : [];
        return ToResponse(invoice, invoice.StudentId is { } sid ? names.GetValueOrDefault(sid) : null, lines);
    }

    public Task<InvoiceResponse> CreateInvoiceAsync(CreateInvoiceRequest request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteWithRetryAsync(token => CreateInvoiceOnceAsync(request, token), cancellationToken);

    private async Task<InvoiceResponse> CreateInvoiceOnceAsync(CreateInvoiceRequest request, CancellationToken cancellationToken)
    {
        if (request.Lines.Count == 0)
        {
            throw new DomainException("INVOICE_LINES_REQUIRED", "At least one invoice line is required.");
        }
        if (request.DueDate < request.IssueDate)
        {
            throw new DomainException("INVALID_DUE_DATE", "Due date cannot be before the issue date.");
        }

        var student = await db.Students.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StudentId, cancellationToken)
            ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");
        if (student.Status == StudentStatus.Archived)
        {
            throw new DomainException("STUDENT_ARCHIVED", "Invoices cannot be issued to an archived student.");
        }
        if (request.GroupId is { } groupId && !await db.Groups.AnyAsync(x => x.Id == groupId, cancellationToken))
        {
            throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        }

        var lines = request.Lines.Select((x, index) =>
        {
            if (x.Quantity <= 0)
            {
                throw new DomainException("INVALID_INVOICE_QUANTITY", "Invoice line quantity must be greater than zero.");
            }
            if (x.UnitAmount < 0)
            {
                throw new DomainException("INVALID_INVOICE_AMOUNT", "Invoice line unit amount cannot be negative.");
            }
            Money.RequireScale(x.UnitAmount, "Invoice line unit amount");
            var unitAmount = x.UnitAmount;
            var amount = Money.Round(x.Quantity * unitAmount);
            if (amount <= 0)
            {
                throw new DomainException("INVALID_INVOICE_AMOUNT", "Invoice line amount must be greater than zero.");
            }

            return new InvoiceLine
            {
                Description = x.Description.Trim(),
                Quantity = x.Quantity,
                UnitAmount = unitAmount,
                LineAmount = amount,
                SortOrder = index + 1
            };
        }).ToList();

        var subtotal = Money.Round(lines.Sum(x => x.LineAmount));
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            var number = await sequences.NextFormattedAsync("invoice", "INV", cancellationToken);
            var invoice = new Invoice
            {
                TenantId = tenantId,
                Number = number,
                StudentId = student.Id,
                GroupId = request.GroupId,
                IssueDate = request.IssueDate,
                DueDate = request.DueDate,
                Currency = Money.Currency,
                Subtotal = subtotal,
                TotalAmount = subtotal,
                PaidAmount = 0m,
                Status = InvoiceStatus.Issued,
                Notes = Clean(request.Notes),
                CreatedByUserId = userId,
                CreatedAt = now,
                UpdatedAt = now
            };
            foreach (var line in lines)
            {
                line.TenantId = tenantId;
                line.InvoiceId = invoice.Id;
                line.CreatedAt = now;
                line.UpdatedAt = now;
            }

            db.Invoices.Add(invoice);
            db.InvoiceLines.AddRange(lines);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "invoice.issued", "Invoice", invoice.Id,
                null, new { invoice.Number, invoice.TotalAmount, invoice.StudentId }, null, null, cancellationToken);
            await outbox.EnqueueAsync(tenantId, "InvoiceIssued", "Invoice", invoice.Id,
                new { invoice.Id, invoice.Number, invoice.TotalAmount }, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(invoice, student.FullName, lines);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task<InvoiceResponse> VoidInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteWithRetryAsync(token => VoidInvoiceOnceAsync(id, token), cancellationToken);

    private async Task<InvoiceResponse> VoidInvoiceOnceAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // Lock the invoice before checking its balance. A concurrent cash
            // payment must not allocate after the voidability check and before
            // the void is saved.
            await LockInvoicesAsync(tenantId, [id], cancellationToken);
            db.ChangeTracker.Clear();

            var invoice = await db.Invoices.SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new DomainException("INVOICE_NOT_FOUND", "Invoice not found.");
            if (invoice.Status is InvoiceStatus.Void or InvoiceStatus.Paid)
            {
                throw new DomainException("INVOICE_NOT_VOIDABLE", "This invoice cannot be voided.");
            }
            if (invoice.PaidAmount > 0)
            {
                throw new DomainException("INVOICE_HAS_PAYMENTS", "Reverse the recorded payments before voiding this invoice.");
            }

            var hasPendingPayment = await db.PaymentAllocations.AnyAsync(
                x => x.InvoiceId == id && x.ReversedAmount < x.Amount &&
                     db.Payments.Any(p => p.Id == x.PaymentId && p.Status == PaymentStatus.Pending),
                cancellationToken);
            if (hasPendingPayment)
            {
                throw new DomainException("INVOICE_HAS_PENDING_PAYMENTS",
                    "A payment for this invoice is still pending. Resolve it before voiding the invoice.");
            }

            invoice.Status = InvoiceStatus.Void;
            invoice.VoidedAt = clock.UtcNow;
            invoice.VoidedByUserId = userId;
            await audit.WriteAsync(invoice.TenantId, userId, AuditActorType.User, "invoice.voided", "Invoice", invoice.Id,
                null, new { invoice.Number }, null, null, cancellationToken);
            await outbox.EnqueueAsync(invoice.TenantId, "InvoiceVoided", "Invoice", invoice.Id, new { invoice.Id }, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            var lines = await db.InvoiceLines.AsNoTracking().Where(x => x.InvoiceId == id).OrderBy(x => x.SortOrder).ToListAsync(cancellationToken);
            var names = invoice.StudentId is { } sid ? await StudentNamesAsync([sid], cancellationToken) : [];
            var response = ToResponse(invoice, invoice.StudentId is { } studentId ? names.GetValueOrDefault(studentId) : null, lines);
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<PagedResult<PaymentResponse>> ListPaymentsAsync(string? cursor, int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 100);
        var page = PageCursor.Decode(cursor);
        var query = db.Payments.AsNoTracking();
        if (page is { } p)
        {
            query = query.Where(x => x.CreatedAt < p.CreatedAt || (x.CreatedAt == p.CreatedAt && x.Id.CompareTo(p.Id) < 0));
        }

        var rows = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        var payments = rows.Take(limit).ToList();
        var ids = payments.Select(x => x.Id).ToList();
        var allocations = await db.PaymentAllocations.AsNoTracking().Where(x => ids.Contains(x.PaymentId)).ToListAsync(cancellationToken);
        var byPayment = allocations.GroupBy(x => x.PaymentId).ToDictionary(x => x.Key, x => x.ToList());
        var invoiceIds = allocations.Select(x => x.InvoiceId).Distinct().ToList();
        var invoiceNumbers = await db.Invoices.AsNoTracking().Where(x => invoiceIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Number, cancellationToken);
        var names = await StudentNamesAsync(payments.Select(x => x.StudentId), cancellationToken);
        var next = hasMore && payments.Count > 0 ? PageCursor.Encode(payments[^1].CreatedAt, payments[^1].Id) : null;

        return new PagedResult<PaymentResponse>(
            payments.Select(x => ToResponse(x, names.GetValueOrDefault(x.StudentId, string.Empty),
                byPayment.GetValueOrDefault(x.Id, []), invoiceNumbers)).ToList(),
            next);
    }

    public async Task<PaymentResponse> CreatePaymentAsync(CreatePaymentRequest request, string idempotencyKey, CancellationToken cancellationToken)
    {
        Money.RequirePositive(request.Amount, "Payment amount");
        Money.RequireScale(request.Amount, "Payment amount");
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 200)
        {
            throw new DomainException("IDEMPOTENCY_KEY_REQUIRED", "A valid Idempotency-Key header is required.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var requestHash = Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request, JsonOptions))))
            .ToLowerInvariant();

        // Validate request shape before opening a transaction. An undefined
        // method must not create a payment, allocation, attempt, or invoice side
        // effect, including for numeric strings such as "999" or "-1".
        var method = EnumValues.ParseRequired<PaymentMethod>(request.Method);
        if (request.Allocations is null || request.Allocations.Count == 0)
        {
            throw new DomainException("PAYMENT_ALLOCATIONS_REQUIRED", "Every payment must include explicit invoice allocations.");
        }
        if (request.Allocations.GroupBy(x => x.InvoiceId).Any(x => x.Count() > 1))
        {
            throw new DomainException("DUPLICATE_ALLOCATION", "Each invoice may appear only once in a payment.");
        }

        // Normalize and validate monetary inputs exactly once. Storage, invoice
        // crediting, validation, and response construction all use this list, so
        // a sub-cent value can never round differently at two layers.
        var normalizedAllocations = request.Allocations.Select(x =>
        {
            Money.RequirePositive(x.Amount, "Allocation amount");
            Money.RequireScale(x.Amount, "Allocation amount");
            return new AllocationRequest(x.InvoiceId, x.Amount);
        }).ToList();

        var student = await db.Students.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StudentId, cancellationToken)
            ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");
        if (student.Status == StudentStatus.Archived)
        {
            throw new DomainException("STUDENT_ARCHIVED", "Payments cannot be recorded for an archived student.");
        }

        var amount = request.Amount;
        var allocationTotal = normalizedAllocations.Sum(x => x.Amount);
        if (allocationTotal != amount)
        {
            throw new DomainException("PAYMENT_ALLOCATION_MISMATCH", "The allocations must sum exactly to the payment amount.");
        }

        if (method == PaymentMethod.Online && !paymentProvider.IsConfigured)
        {
            throw new ProviderNotConfiguredException(paymentProvider.Name);
        }

        // Session-scoped advisory lock spans claim + provider I/O so a concurrent
        // duplicate with the same key returns 409 while this request is alive,
        // and a crashed request releases the lock so the next retry can resume.
        var lockKey = $"payment-idempotency:{tenantId:N}:{idempotencyKey}";
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            if (!await TrySessionAdvisoryLockAsync(lockKey, cancellationToken))
            {
                throw new DomainException("IDEMPOTENCY_IN_PROGRESS",
                    "A payment with this Idempotency-Key is still being processed. Retry after it completes.");
            }

            try
            {
                var existingRecord = await db.IdempotencyRecords.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.Key == idempotencyKey && x.Endpoint == PaymentIdempotencyEndpoint,
                        cancellationToken);
                if (existingRecord is not null)
                {
                    if (existingRecord.Status == IdempotencyStatus.InProgress)
                    {
                        return await ResumeIncompleteOnlineCheckoutAsync(
                            existingRecord, requestHash, tenantId, idempotencyKey, cancellationToken);
                    }

                    return ReplayIdempotency(existingRecord, requestHash);
                }

                if (await db.Payments.AsNoTracking().AnyAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken))
                {
                    throw new DomainException("IDEMPOTENCY_KEY_EXPIRED",
                        "The idempotency record for this key has expired or been cleaned up. Use a new Idempotency-Key.");
                }

                var claim = await unitOfWork.ExecuteWithRetryAsync(
                    token => CreatePaymentClaimAsync(request, normalizedAllocations, idempotencyKey, requestHash, method, student, tenantId, userId, amount, token),
                    cancellationToken);
                db.ChangeTracker.Clear();
                if (claim.Replayed)
                {
                    return claim.ImmediateResponse!;
                }
                if (!claim.RequiresCheckout)
                {
                    return claim.ImmediateResponse!;
                }

                return await CompleteOnlineCheckoutAsync(claim, cancellationToken);
            }
            finally
            {
                await ReleaseSessionAdvisoryLockAsync(lockKey);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private async Task<PaymentResponse> ResumeIncompleteOnlineCheckoutAsync(
        IdempotencyRecord existingRecord,
        string requestHash,
        Guid tenantId,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(existingRecord.RequestHash, requestHash, StringComparison.Ordinal))
        {
            throw new DomainException("IDEMPOTENCY_KEY_REUSED",
                "This Idempotency-Key was already used for a different payment request.");
        }

        if (existingRecord.ExpiresAt <= clock.UtcNow)
        {
            throw new DomainException("IDEMPOTENCY_KEY_EXPIRED",
                "The idempotency window for this key has expired. Use a new Idempotency-Key.");
        }

        var payment = await db.Payments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken);
        if (payment is null)
        {
            // Orphan InProgress rows (no payment) can only appear from partial
            // manual state or a failed claim outside the normal transaction.
            // After a short stale window, expire the record so a retry can claim.
            const int orphanStaleMinutes = 2;
            if (existingRecord.CreatedAt.AddMinutes(orphanStaleMinutes) <= clock.UtcNow)
            {
                await unitOfWork.ExecuteWithRetryAsync(async token =>
                {
                    var orphan = await db.IdempotencyRecords.SingleOrDefaultAsync(
                        x => x.Id == existingRecord.Id, token);
                    if (orphan is not null && orphan.Status == IdempotencyStatus.InProgress)
                    {
                        orphan.ExpiresAt = clock.UtcNow;
                        await db.SaveChangesAsync(token);
                    }
                }, cancellationToken);
                throw new DomainException("IDEMPOTENCY_KEY_EXPIRED",
                    "The idempotency window for this key has expired. Use a new Idempotency-Key.");
            }

            throw new DomainException("IDEMPOTENCY_IN_PROGRESS",
                "A payment with this Idempotency-Key is still being processed. Retry after it completes.");
        }

        if (payment.Status == PaymentStatus.Failed)
        {
            // Failure finalization may have crashed after marking the payment
            // failed. Rebuild a fail-closed stored outcome and refuse silent retry.
            var failure = new DomainException("PAYMENT_PROVIDER_ERROR",
                "The original payment attempt failed. Use a new Idempotency-Key to try again.");
            var claim = PaymentClaim.ForCheckout(tenantId, payment.Id, payment.Number, payment.Amount, payment.Currency,
                string.Empty, null, null, idempotencyKey);
            await unitOfWork.ExecuteWithRetryAsync(
                token => FinalizeFailedPaymentAsync(claim, failure, token), cancellationToken);
            throw failure;
        }

        if (payment.Method != PaymentMethod.Online || payment.Status != PaymentStatus.Pending)
        {
            throw new DomainException("IDEMPOTENCY_RECORD_INVALID",
                "The idempotency record is incomplete and cannot be safely replayed.");
        }

        var names = await StudentNamesAsync([payment.StudentId], cancellationToken);
        var studentName = names.GetValueOrDefault(payment.StudentId, string.Empty);
        var claimForResume = PaymentClaim.ForCheckout(
            tenantId, payment.Id, payment.Number, payment.Amount, payment.Currency,
            studentName, null, null, idempotencyKey);

        var attempt = await db.PaymentAttempts.AsNoTracking()
            .Where(x => x.PaymentId == payment.Id)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (attempt is not null &&
            !string.IsNullOrWhiteSpace(attempt.ProviderOrderId) &&
            !attempt.ProviderOrderId.StartsWith("pending:", StringComparison.Ordinal))
        {
            // Checkout already returned a real provider order; finalize may have
            // crashed before completing the idempotency record. Rebuild the 201.
            var checkout = new PaymentCheckoutResult(
                attempt.Provider,
                attempt.ProviderOrderId,
                $"{attempt.ProviderOrderId}",
                clock.UtcNow.AddMinutes(30));
            // Prefer a previously stored checkout URL when present.
            if (!string.IsNullOrWhiteSpace(attempt.ResponseJson))
            {
                try
                {
                    using var doc = JsonDocument.Parse(attempt.ResponseJson);
                    if (doc.RootElement.TryGetProperty("hasCheckoutUrl", out _) ||
                        doc.RootElement.TryGetProperty("ProviderOrderId", out _) ||
                        doc.RootElement.TryGetProperty("providerOrderId", out _))
                    {
                        // ResponseJson after finalize stores redacted metadata only.
                        // Reconstruct a stable local checkout URL for fake/sandbox resumes.
                        checkout = new PaymentCheckoutResult(
                            attempt.Provider,
                            attempt.ProviderOrderId,
                            attempt.Provider.Equals("FakePayment", StringComparison.Ordinal)
                                ? $"https://payments.local.test/checkout/{attempt.ProviderOrderId}"
                                : $"https://checkout.resume/{attempt.ProviderOrderId}",
                            clock.UtcNow.AddMinutes(30));
                    }
                }
                catch (JsonException)
                {
                    // Fall through with the reconstructed checkout above.
                }
            }

            return await unitOfWork.ExecuteWithRetryAsync(
                token => FinalizeCheckoutAsync(claimForResume, checkout, token), cancellationToken);
        }

        return await CompleteOnlineCheckoutAsync(claimForResume, cancellationToken);
    }

    private async Task<PaymentResponse> CompleteOnlineCheckoutAsync(PaymentClaim claim, CancellationToken cancellationToken)
    {
        // Provider I/O is deliberately outside the invoice/idempotency
        // transaction. A slow or hung provider must not hold accounting row
        // locks. The session advisory lock still fences concurrent duplicates.
        PaymentCheckoutResult checkout;
        try
        {
            checkout = await paymentProvider.CreateCheckoutAsync(new PaymentCheckoutRequest(
                claim.TenantId, claim.PaymentId, claim.Amount, claim.Currency,
                $"EduCore payment {claim.PaymentNumber}", claim.StudentName,
                claim.GuardianEmail, claim.GuardianPhone), cancellationToken);
        }
        catch (Exception exception)
        {
            var failure = MapProviderFailure(exception);
            try
            {
                await unitOfWork.ExecuteWithRetryAsync(
                    token => FinalizeFailedPaymentAsync(claim, failure, token), CancellationToken.None);
            }
            catch
            {
                // Preserve the provider failure for the caller. The pending
                // attempt remains recoverable by reconciliation/resume.
            }

            throw failure;
        }

        return await unitOfWork.ExecuteWithRetryAsync(
            token => FinalizeCheckoutAsync(claim, checkout, token), cancellationToken);
    }

    private async Task<bool> TrySessionAdvisoryLockAsync(string lockKey, CancellationToken cancellationToken)
    {
        var acquired = await db.Database
            .SqlQueryRaw<bool>("SELECT pg_try_advisory_lock(hashtextextended({0}, 0)) AS \"Value\"", lockKey)
            .SingleAsync(cancellationToken);
        return acquired;
    }

    private Task ReleaseSessionAdvisoryLockAsync(string lockKey) =>
        db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock(hashtextextended({0}, 0))", lockKey);

    private async Task<PaymentClaim> CreatePaymentClaimAsync(
        CreatePaymentRequest request,
        IReadOnlyList<AllocationRequest> normalizedAllocations,
        string idempotencyKey,
        string requestHash,
        PaymentMethod method,
        Student student,
        Guid tenantId,
        Guid userId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            var lockKey = $"payment-idempotency:{tenantId:N}:{idempotencyKey}";
            var acquired = await db.Database
                .SqlQueryRaw<bool>("SELECT pg_try_advisory_xact_lock(hashtextextended({0}, 0)) AS \"Value\"", lockKey)
                .SingleAsync(cancellationToken);
            if (!acquired)
            {
                throw new DomainException("IDEMPOTENCY_IN_PROGRESS",
                    "A payment with this Idempotency-Key is still being processed. Retry after it completes.");
            }

            var existingRecord = await db.IdempotencyRecords.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Key == idempotencyKey && x.Endpoint == PaymentIdempotencyEndpoint,
                    cancellationToken);
            if (existingRecord is not null)
            {
                var replay = ReplayIdempotency(existingRecord, requestHash);
                await transaction.CommitAsync(cancellationToken);
                return PaymentClaim.FromReplay(replay);
            }

            if (await db.Payments.AsNoTracking().AnyAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken))
            {
                throw new DomainException("IDEMPOTENCY_KEY_EXPIRED",
                    "The idempotency record for this key has expired or been cleaned up. Use a new Idempotency-Key.");
            }

            var invoiceIds = normalizedAllocations.Select(x => x.InvoiceId).ToList();
            await LockInvoicesAsync(tenantId, invoiceIds, cancellationToken);
            var invoices = await db.Invoices.Where(x => invoiceIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
            if (invoices.Count != invoiceIds.Count)
            {
                throw new DomainException("INVOICE_NOT_FOUND", "One or more allocated invoices were not found.");
            }

            var now = clock.UtcNow;
            // Pending online checkouts reserve the invoice balance for the
            // provider checkout window. Without this reservation two distinct
            // Idempotency-Keys could both pass the balance check and capture
            // the same invoice, leaving one charge stranded as an overpayment.
            var reservationCutoff = now.AddHours(-1);
            var reservedByInvoice = await (
                    from allocation in db.PaymentAllocations.AsNoTracking()
                    join pendingPayment in db.Payments.AsNoTracking() on allocation.PaymentId equals pendingPayment.Id
                    where invoiceIds.Contains(allocation.InvoiceId) &&
                          pendingPayment.Status == PaymentStatus.Pending &&
                          pendingPayment.Method == PaymentMethod.Online &&
                          pendingPayment.CreatedAt >= reservationCutoff
                    group allocation by allocation.InvoiceId
                    into reserved
                    select new { InvoiceId = reserved.Key, Amount = reserved.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.InvoiceId, x => x.Amount, cancellationToken);

            foreach (var allocation in normalizedAllocations)
            {
                var invoice = invoices[allocation.InvoiceId];
                if (invoice.StudentId != student.Id)
                {
                    throw new DomainException("INVOICE_STUDENT_MISMATCH", "All invoices must belong to the paying student.");
                }
                if (invoice.Status is InvoiceStatus.Void or InvoiceStatus.Draft)
                {
                    throw new DomainException("INVOICE_NOT_PAYABLE", "A void or draft invoice cannot receive payments.");
                }
                var reserved = reservedByInvoice.GetValueOrDefault(invoice.Id);
                var balance = Money.Round(invoice.TotalAmount - invoice.PaidAmount - reserved);
                if (allocation.Amount > balance)
                {
                    throw new DomainException("PAYMENT_OVERPAYMENT", $"Allocation exceeds the outstanding balance of invoice {invoice.Number}.");
                }
            }
            var idempotency = new IdempotencyRecord
            {
                TenantId = tenantId,
                Key = idempotencyKey,
                Endpoint = PaymentIdempotencyEndpoint,
                RequestHash = requestHash,
                Status = IdempotencyStatus.InProgress,
                CreatedAt = now,
                ExpiresAt = now.AddDays(7)
            };
            db.IdempotencyRecords.Add(idempotency);

            var number = await sequences.NextFormattedAsync("payment", "PAY", cancellationToken);
            var payment = new Payment
            {
                TenantId = tenantId,
                Number = number,
                StudentId = student.Id,
                Amount = amount,
                Currency = Money.Currency,
                Method = method,
                Source = method == PaymentMethod.Online ? PaymentSource.Provider : PaymentSource.Teacher,
                Status = method == PaymentMethod.Online ? PaymentStatus.Pending : PaymentStatus.Completed,
                Provider = method == PaymentMethod.Online ? paymentProvider.Name : request.Provider,
                ProviderReference = Clean(request.ProviderReference),
                IdempotencyKey = idempotencyKey,
                PaidAt = method == PaymentMethod.Cash ? now : null,
                RecordedByUserId = userId,
                Notes = Clean(request.Notes),
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Payments.Add(payment);

            var allocations = normalizedAllocations.Select(x => new PaymentAllocation
            {
                TenantId = tenantId,
                PaymentId = payment.Id,
                InvoiceId = x.InvoiceId,
                Amount = x.Amount,
                CreatedAt = now,
                UpdatedAt = now
            }).ToList();
            db.PaymentAllocations.AddRange(allocations);
            var invoiceNumbers = invoices.ToDictionary(x => x.Key, x => x.Value.Number);

            if (method == PaymentMethod.Online)
            {
                // Persist the attempt in the claim transaction, before the
                // provider call. The placeholder is a client reference that
                // the finalize transaction replaces with the provider order id.
                db.PaymentAttempts.Add(new PaymentAttempt
                {
                    TenantId = tenantId,
                    PaymentId = payment.Id,
                    Provider = paymentProvider.Name,
                    ProviderOrderId = $"pending:{payment.Id:N}",
                    Amount = payment.Amount,
                    Currency = payment.Currency,
                    Status = PaymentAttemptStatus.Pending,
                    ResponseJson = JsonSerializer.Serialize(new { clientReference = payment.Id.ToString("N") }, JsonOptions),
                    CreatedAt = now,
                    UpdatedAt = now
                });
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return PaymentClaim.ForCheckout(tenantId, payment.Id, payment.Number, payment.Amount, payment.Currency,
                    student.FullName, student.GuardianEmail, student.GuardianPhone, idempotencyKey);
            }

            ApplyPaymentToInvoices(invoices, normalizedAllocations);
            var response = ToResponse(payment, student.FullName, allocations, invoiceNumbers);
            idempotency.Status = IdempotencyStatus.Completed;
            idempotency.ResponseStatusCode = 201;
            idempotency.ResponseJson = JsonSerializer.Serialize(response, JsonOptions);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "payment.created", "Payment", payment.Id,
                null, new { payment.Number, payment.Amount, payment.Method, payment.Status }, null, null, cancellationToken);
            await outbox.EnqueueAsync(tenantId, "PaymentCreated", "Payment", payment.Id,
                new { payment.Id, payment.Number, payment.Amount, payment.Status }, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return PaymentClaim.WithImmediateResponse(response);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<PaymentResponse> FinalizeCheckoutAsync(
        PaymentClaim claim,
        PaymentCheckoutResult checkout,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            await LockPaymentAsync(claim.TenantId, claim.PaymentId, cancellationToken);
            db.ChangeTracker.Clear();

            var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == claim.PaymentId, cancellationToken)
                ?? throw new DomainException("PAYMENT_NOT_FOUND", "Payment not found.");
            var allocations = await db.PaymentAllocations.Where(x => x.PaymentId == payment.Id).ToListAsync(cancellationToken);
            var invoiceIds = allocations.Select(x => x.InvoiceId).Distinct().ToList();
            var invoices = await db.Invoices.Where(x => invoiceIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.Number, cancellationToken);

            var attempt = await db.PaymentAttempts
                .Where(x => x.PaymentId == payment.Id && x.Provider == checkout.Provider)
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (attempt is null)
            {
                attempt = new PaymentAttempt
                {
                    TenantId = claim.TenantId,
                    PaymentId = payment.Id,
                    Provider = checkout.Provider,
                    ProviderOrderId = checkout.ProviderOrderId,
                    Amount = payment.Amount,
                    Currency = payment.Currency,
                    Status = PaymentAttemptStatus.Pending,
                    CreatedAt = clock.UtcNow,
                    UpdatedAt = clock.UtcNow
                };
                db.PaymentAttempts.Add(attempt);
            }
            else
            {
                attempt.ProviderOrderId = checkout.ProviderOrderId;
                attempt.Status = PaymentAttemptStatus.Pending;
                attempt.UpdatedAt = clock.UtcNow;
            }

            attempt.ResponseJson = JsonSerializer.Serialize(
                new { checkout.ProviderOrderId, checkout.ExpiresAt, hasCheckoutUrl = true }, JsonOptions);

            var names = await StudentNamesAsync([payment.StudentId], cancellationToken);
            var response = ToResponse(payment, names.GetValueOrDefault(payment.StudentId, string.Empty),
                allocations, invoices) with
            {
                CheckoutUrl = checkout.CheckoutUrl,
                CheckoutExpiresAt = checkout.ExpiresAt
            };

            var record = await db.IdempotencyRecords.SingleOrDefaultAsync(
                x => x.Key == claim.IdempotencyKey && x.Endpoint == PaymentIdempotencyEndpoint, cancellationToken)
                ?? throw new DomainException("IDEMPOTENCY_RECORD_INVALID",
                    "The idempotency record is missing; the checkout cannot be safely completed.");
            record.Status = IdempotencyStatus.Completed;
            record.ResponseStatusCode = 201;
            record.ResponseJson = JsonSerializer.Serialize(response, JsonOptions);

            await audit.WriteAsync(claim.TenantId, payment.RecordedByUserId, AuditActorType.User, "payment.created",
                "Payment", payment.Id, null,
                new { payment.Number, payment.Amount, payment.Method, payment.Status }, null, null, cancellationToken);
            await outbox.EnqueueAsync(claim.TenantId, "PaymentCreated", "Payment", payment.Id,
                new { payment.Id, payment.Number, payment.Amount, payment.Status }, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task FinalizeFailedPaymentAsync(
        PaymentClaim claim,
        DomainException failure,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            await LockPaymentAsync(claim.TenantId, claim.PaymentId, cancellationToken);
            db.ChangeTracker.Clear();
            var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == claim.PaymentId, cancellationToken)
                ?? throw new DomainException("PAYMENT_NOT_FOUND", "Payment not found.");
            if (payment.Status == PaymentStatus.Pending)
            {
                payment.Status = PaymentStatus.Failed;
            }

            var attempt = await db.PaymentAttempts
                .Where(x => x.PaymentId == payment.Id && x.Status == PaymentAttemptStatus.Pending)
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (attempt is not null)
            {
                attempt.Status = PaymentAttemptStatus.Failed;
                attempt.UpdatedAt = clock.UtcNow;
            }

            var record = await db.IdempotencyRecords.SingleOrDefaultAsync(
                x => x.Key == claim.IdempotencyKey && x.Endpoint == PaymentIdempotencyEndpoint, cancellationToken)
                ?? throw new DomainException("IDEMPOTENCY_RECORD_INVALID",
                    "The idempotency record is missing; the provider failure cannot be recorded.");
            record.Status = IdempotencyStatus.Completed;
            record.ResponseStatusCode = failure.Code == "PAYMENT_PROVIDER_TIMEOUT"
                ? 504
                : 502;
            record.ResponseJson = JsonSerializer.Serialize(new StoredIdempotencyError(failure.Code, failure.Message), JsonOptions);

            await audit.WriteAsync(claim.TenantId, payment.RecordedByUserId, AuditActorType.User, "payment.provider_failed",
                "Payment", payment.Id, null, new { payment.Number, failure.Code }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private PaymentResponse ReplayIdempotency(IdempotencyRecord record, string requestHash)
    {
        if (!string.Equals(record.RequestHash, requestHash, StringComparison.Ordinal))
        {
            throw new DomainException("IDEMPOTENCY_KEY_REUSED",
                "This Idempotency-Key was already used for a different payment request.");
        }

        if (record.ExpiresAt <= clock.UtcNow)
        {
            throw new DomainException("IDEMPOTENCY_KEY_EXPIRED",
                "The idempotency window for this key has expired. Use a new Idempotency-Key.");
        }

        if (record.Status == IdempotencyStatus.InProgress)
        {
            throw new DomainException("IDEMPOTENCY_IN_PROGRESS",
                "A payment with this Idempotency-Key is still being processed. Retry after it completes.");
        }

        if (record.Status != IdempotencyStatus.Completed || string.IsNullOrWhiteSpace(record.ResponseJson))
        {
            throw new DomainException("IDEMPOTENCY_RECORD_INVALID",
                "The idempotency record is incomplete and cannot be safely replayed.");
        }

        if (record.ResponseStatusCode is not (200 or 201))
        {
            var storedError = JsonSerializer.Deserialize<StoredIdempotencyError>(record.ResponseJson, JsonOptions);
            throw new DomainException(storedError?.Code ?? "PAYMENT_PROVIDER_ERROR",
                storedError?.Message ?? "The original payment attempt failed. Use a new Idempotency-Key to try again.");
        }

        var response = JsonSerializer.Deserialize<PaymentResponse>(record.ResponseJson, JsonOptions)
            ?? throw new DomainException("IDEMPOTENCY_RECORD_INVALID",
                "The stored payment response could not be read.");

        // A stored checkout URL is only useful while the provider payment token
        // is alive. Fail closed after expiry instead of replaying a dead 201.
        if (response.CheckoutUrl is not null &&
            response.CheckoutExpiresAt is { } checkoutExpiresAt &&
            checkoutExpiresAt <= clock.UtcNow)
        {
            throw new DomainException("PAYMENT_CHECKOUT_EXPIRED",
                "The original checkout link has expired. Retry with a new Idempotency-Key.");
        }

        return response;
    }

    private static bool IsIdempotencyUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres &&
        postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
        postgres.ConstraintName is { } constraint &&
        (constraint.Contains("idempotency", StringComparison.OrdinalIgnoreCase) ||
         constraint.Contains("reversals_tenant_id_idempotency_key", StringComparison.OrdinalIgnoreCase));

    private static DomainException MapProviderFailure(Exception exception) => exception switch
    {
        DomainException domain => domain,
        TimeoutException or OperationCanceledException => new DomainException("PAYMENT_PROVIDER_TIMEOUT",
            "The payment provider timed out before checkout completed. No invoice was credited."),
        _ => new DomainException("PAYMENT_PROVIDER_ERROR",
            "The payment provider could not create a checkout. No invoice was credited.")
    };

    private sealed record StoredIdempotencyError(string Code, string Message);

    private sealed record PaymentClaim(
        Guid TenantId,
        Guid PaymentId,
        string PaymentNumber,
        decimal Amount,
        string Currency,
        string StudentName,
        string? GuardianEmail,
        string? GuardianPhone,
        string IdempotencyKey,
        PaymentResponse? ImmediateResponse,
        bool RequiresCheckout,
        bool Replayed)
    {
        public static PaymentClaim FromReplay(PaymentResponse response) =>
            new(Guid.Empty, Guid.Empty, string.Empty, 0m, Money.Currency, string.Empty, null, null, string.Empty,
                response, false, true);

        public static PaymentClaim WithImmediateResponse(PaymentResponse response) =>
            new(Guid.Empty, response.Id, response.Number, response.Amount, response.Currency, response.StudentName,
                null, null, string.Empty, response, false, false);

        public static PaymentClaim ForCheckout(
            Guid tenantId, Guid paymentId, string paymentNumber, decimal amount, string currency,
            string studentName, string? guardianEmail, string? guardianPhone, string idempotencyKey) =>
            new(tenantId, paymentId, paymentNumber, amount, currency, studentName, guardianEmail, guardianPhone,
                idempotencyKey, null, true, false);
    }
    public async Task<PaymentResponse> ReversePaymentAsync(Guid paymentId, ReversePaymentRequest request,
        string idempotencyKey, CancellationToken cancellationToken)
    {
        Money.RequirePositive(request.Amount, "Reversal amount");
        Money.RequireScale(request.Amount, "Reversal amount");
        _ = EnumValues.ParseRequired<ReversalType>(request.Type);
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new DomainException("REVERSAL_REASON_REQUIRED", "A reversal reason is required.");
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 200)
        {
            throw new DomainException("IDEMPOTENCY_KEY_REQUIRED",
                "A valid Idempotency-Key header is required for payment reversals.");
        }

        // The hash binds the key to both the payment and the exact request so a
        // key reused for another reversal is rejected instead of replaying an
        // unrelated financial outcome.
        var requestHash = Convert.ToHexString(SHA256.HashData(
                Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { paymentId, request }, JsonOptions))))
            .ToLowerInvariant();
        var existingRecord = await db.IdempotencyRecords.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Key == idempotencyKey && x.Endpoint == ReversalIdempotencyEndpoint,
                cancellationToken);
        if (existingRecord is not null)
        {
            return ReplayIdempotency(existingRecord, requestHash);
        }

        // A reversal row outlives the idempotency record. If the key is already
        // recorded but the cached response is gone, fail closed rather than
        // applying a second reversal.
        if (await db.Reversals.AsNoTracking().AnyAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken))
        {
            throw new DomainException("IDEMPOTENCY_KEY_EXPIRED",
                "The idempotency record for this key has expired or been cleaned up. Use a new Idempotency-Key.");
        }

        return await unitOfWork.ExecuteWithRetryAsync(
            token => ReversePaymentOnceAsync(paymentId, request, idempotencyKey, requestHash, token), cancellationToken);
    }

    private async Task<PaymentResponse> ReversePaymentOnceAsync(Guid paymentId, ReversePaymentRequest request,
        string idempotencyKey, string requestHash, CancellationToken cancellationToken)
    {
        var type = EnumValues.ParseRequired<ReversalType>(request.Type);
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // Serialize same-key reversals across payments. The payment row lock
            // only protects retries for the same payment; without this lock two
            // requests reusing one key on different payments race the unique
            // idempotency indexes and one surfaces as an unhandled 500.
            var lockKey = $"reversal-idempotency:{tenantId:N}:{idempotencyKey}";
            var acquired = await db.Database
                .SqlQueryRaw<bool>("SELECT pg_try_advisory_xact_lock(hashtextextended({0}, 0)) AS \"Value\"", lockKey)
                .SingleAsync(cancellationToken);
            if (!acquired)
            {
                throw new DomainException("IDEMPOTENCY_IN_PROGRESS",
                    "A reversal with this Idempotency-Key is still being processed. Retry after it completes.");
            }

            _ = await db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
                ?? throw new DomainException("PAYMENT_NOT_FOUND", "Payment not found.");
            var discoveredInvoiceIds = await db.PaymentAllocations.AsNoTracking()
                .Where(x => x.PaymentId == paymentId).Select(x => x.InvoiceId).Distinct().ToListAsync(cancellationToken);
            await LockInvoicesAsync(tenantId, discoveredInvoiceIds, cancellationToken);
            await LockPaymentAsync(tenantId, paymentId, cancellationToken);
            db.ChangeTracker.Clear();

            // Re-check under the payment lock: a concurrent retry with the same
            // key either already committed a reversal (safe replay) or is still
            // holding this lock (we wait, then observe the completed record).
            var committedRecord = await db.IdempotencyRecords.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Key == idempotencyKey && x.Endpoint == ReversalIdempotencyEndpoint,
                    cancellationToken);
            if (committedRecord is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ReplayIdempotency(committedRecord, requestHash);
            }

            if (await db.Reversals.AsNoTracking().AnyAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken))
            {
                throw new DomainException("IDEMPOTENCY_KEY_EXPIRED",
                    "The idempotency record for this key has expired or been cleaned up. Use a new Idempotency-Key.");
            }

            var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
                ?? throw new DomainException("PAYMENT_NOT_FOUND", "Payment not found.");
            if (payment.Status != PaymentStatus.Completed)
            {
                throw new DomainException("PAYMENT_NOT_REVERSIBLE", "Only a completed payment can be reversed.");
            }

            var allocations = await db.PaymentAllocations
                .Where(x => x.PaymentId == paymentId)
                .OrderBy(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);
            var invoiceIds = allocations.Select(x => x.InvoiceId).Distinct().ToList();
            if (invoiceIds.Except(discoveredInvoiceIds).Any() || discoveredInvoiceIds.Except(invoiceIds).Any())
            {
                throw new DomainException("REVERSAL_ALLOCATION_ERROR", "The payment allocation set changed while reversal locks were acquired.");
            }
            var invoices = await db.Invoices.Where(x => invoiceIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
            if (invoiceIds.Any(id => !invoices.ContainsKey(id)))
            {
                throw new DomainException("REVERSAL_ALLOCATION_ERROR", "A payment allocation references a missing invoice.");
            }

            var alreadyReversed = await db.Reversals
                .Where(x => x.PaymentId == paymentId)
                .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
            var remaining = Money.Round(payment.Amount - alreadyReversed);
            var amount = Money.Round(request.Amount);
            if (amount > remaining)
            {
                throw new DomainException("REVERSAL_EXCEEDS_PAYMENT", "The reversal exceeds the remaining payment amount.");
            }

            // Capture the cached values before mutation so pre-existing drift
            // can be distinguished from the effect of this reversal.
            var recomputeInvoiceIds = allocations.Select(x => x.InvoiceId).Distinct().ToList();
            var cachedBefore = invoices.ToDictionary(x => x.Key, x => x.Value.PaidAmount);
            var expectedBefore = await db.PaymentAllocations.AsNoTracking()
                .Where(x => recomputeInvoiceIds.Contains(x.InvoiceId))
                .GroupBy(x => x.InvoiceId)
                .Select(g => new { InvoiceId = g.Key, Paid = g.Sum(x => x.Amount - x.ReversedAmount) })
                .ToDictionaryAsync(x => x.InvoiceId, x => x.Paid, cancellationToken);

            var reversal = new Reversal
            {
                TenantId = tenantId,
                PaymentId = paymentId,
                Type = type,
                Amount = amount,
                Currency = payment.Currency,
                Reason = request.Reason.Trim(),
                ProviderReference = Clean(request.ProviderReference),
                IdempotencyKey = idempotencyKey,
                CreatedByUserId = userId,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Reversals.Add(reversal);

            var left = amount;
            foreach (var allocation in allocations)
            {
                if (left <= 0)
                {
                    break;
                }

                var reversible = Money.Round(allocation.Amount - allocation.ReversedAmount);
                if (reversible <= 0)
                {
                    continue;
                }

                var applied = Math.Min(left, reversible);
                allocation.ReversedAmount = Money.Round(allocation.ReversedAmount + applied);
                db.ReversalAllocations.Add(new ReversalAllocation
                {
                    TenantId = tenantId,
                    ReversalId = reversal.Id,
                    PaymentAllocationId = allocation.Id,
                    Amount = Money.Round(applied),
                    CreatedAt = now,
                    UpdatedAt = now
                });
                left = Money.Round(left - applied);
            }

            if (left != 0)
            {
                throw new DomainException("REVERSAL_ALLOCATION_ERROR", "The reversal could not be fully allocated.");
            }

            // Reversals are append-only. The original payment amount and status
            // are never rewritten: effective state and retained amount are
            // derived from the allocation reversal totals on every read. This
            // keeps the original financial record auditable.
            var invoiceNumbers = invoices.ToDictionary(x => x.Key, x => x.Value.Number);
            var studentNames = await StudentNamesAsync([payment.StudentId], cancellationToken);
            var response = ToResponse(payment, studentNames.GetValueOrDefault(payment.StudentId, string.Empty),
                allocations, invoiceNumbers);

            // Store the completed response in the same transaction as the
            // reversal so a retry can only observe both or neither.
            db.IdempotencyRecords.Add(new IdempotencyRecord
            {
                TenantId = tenantId,
                Key = idempotencyKey,
                Endpoint = ReversalIdempotencyEndpoint,
                RequestHash = requestHash,
                Status = IdempotencyStatus.Completed,
                ResponseStatusCode = 200,
                ResponseJson = JsonSerializer.Serialize(response, JsonOptions),
                CreatedAt = now,
                ExpiresAt = now.AddDays(7)
            });

            await db.SaveChangesAsync(cancellationToken);

            // paid_amount is a cache. Recompute it from the authoritative
            // allocation rows instead of clamping an incremental subtraction,
            // and surface pre-existing drift rather than silently hiding it.
            var expectedAfter = await db.PaymentAllocations.AsNoTracking()
                .Where(x => recomputeInvoiceIds.Contains(x.InvoiceId))
                .GroupBy(x => x.InvoiceId)
                .Select(g => new { InvoiceId = g.Key, Paid = g.Sum(x => x.Amount - x.ReversedAmount) })
                .ToDictionaryAsync(x => x.InvoiceId, x => x.Paid, cancellationToken);
            foreach (var invoiceId in recomputeInvoiceIds)
            {
                if (!invoices.TryGetValue(invoiceId, out var invoice))
                {
                    continue;
                }

                var derived = Money.Round(Math.Max(0m, expectedAfter.GetValueOrDefault(invoiceId)));
                var derivedBefore = Money.Round(Math.Max(0m, expectedBefore.GetValueOrDefault(invoiceId)));
                if (cachedBefore[invoiceId] != derivedBefore)
                {
                    await audit.WriteAsync(tenantId, userId, AuditActorType.User,
                        "invoice.paid_amount.drift_corrected", "Invoice", invoice.Id,
                        new { PaidAmount = cachedBefore[invoiceId] },
                        new { PaidAmount = derived, DerivedBefore = derivedBefore, ReversalId = reversal.Id },
                        null, null, cancellationToken);
                }

                invoice.PaidAmount = derived;
                invoice.Status = invoice.Status == InvoiceStatus.Void
                    ? InvoiceStatus.Void
                    : derived <= 0
                        ? InvoiceStatus.Issued
                        : derived < invoice.TotalAmount
                            ? InvoiceStatus.PartiallyPaid
                            : InvoiceStatus.Paid;
            }

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "payment.reversed", "Payment", payment.Id,
                null, new { reversal.Id, reversal.Type, reversal.Amount, reversal.Reason }, null, null, cancellationToken);
            await outbox.EnqueueAsync(tenantId, "PaymentReversed", "Payment", payment.Id,
                new { payment.Id, ReversalId = reversal.Id, reversal.Amount }, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch (DbUpdateException exception) when (IsIdempotencyUniqueViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw new DomainException("IDEMPOTENCY_KEY_REUSED",
                "This Idempotency-Key was already used for a different reversal request.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<WebhookProcessingResponse> ProcessWebhookAsync(string provider, string rawBody, string? signature, CancellationToken cancellationToken)
    {
        if (!string.Equals(provider, paymentProvider.Name, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("UNKNOWN_PAYMENT_PROVIDER", "Unknown payment provider.");
        }

        var result = await paymentProvider.VerifyWebhookAsync(rawBody, signature, cancellationToken);
        if (!result.IsValid)
        {
            return new WebhookProcessingResponse(false, "Rejected", null, "The provider signature could not be verified.");
        }

        return await ProcessVerifiedPaymentResultAsync(result, cancellationToken);
    }

    private Task<WebhookProcessingResponse> ProcessVerifiedPaymentResultAsync(
        PaymentWebhookResult result,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteWithRetryAsync(token => ProcessVerifiedPaymentResultOnceAsync(result, token), cancellationToken);

    private async Task<WebhookProcessingResponse> ProcessVerifiedPaymentResultOnceAsync(
        PaymentWebhookResult result,
        CancellationToken cancellationToken)
    {
        Guid? boundTenantId = null;
        var overpaymentEventId = DerivedEventId("overpayment", result.Provider, result.ProviderEventId);
        var integrityEventId = DerivedEventId("allocation-integrity", result.Provider, result.ProviderEventId);
        var canonicalEventId = result.Pending
            ? $"pending:{result.ProviderEventId}"
            : result.Kind switch
            {
                PaymentEventKind.Refund => $"refund:{result.ProviderEventId}",
                PaymentEventKind.Void => $"void:{result.ProviderEventId}",
                _ => result.ProviderEventId
            };
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
                [$"{result.Provider}:{result.ProviderEventId}"], cancellationToken);
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.webhook_lookup', 'true', true)", cancellationToken);
            var discoveredAttempt = await db.PaymentAttempts.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.Provider == result.Provider && x.ProviderOrderId == result.ProviderOrderId, cancellationToken);
            await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.webhook_lookup', 'false', true)", cancellationToken);

            if (discoveredAttempt is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new WebhookProcessingResponse(false, "UnknownOrder", null, "No payment attempt matches this provider order.");
            }

            var tenantId = discoveredAttempt.TenantId;
            boundTenantId = tenantId;
            await BindTenantAsync(tenantId, cancellationToken);
            tenantContext.SetTenant(tenantId, 0, []);

            // Event identity includes the event kind and pending state. A
            // pending callback must not suppress the later terminal callback
            // for the same provider transaction id, and a refund/void callback
            // must not collide with the original charge event.
            var existingEvent = await db.ReconciliationRecords.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Provider == result.Provider && x.ProviderEventId == canonicalEventId, cancellationToken);
            if (existingEvent is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(true, "Duplicate",
                    existingEvent.PaymentId ?? discoveredAttempt.PaymentId, "The provider event was already processed.");
            }

            if (discoveredAttempt.PaymentId is not { } paymentId)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new WebhookProcessingResponse(false, "MissingPayment", null, "The payment attempt has no payment.");
            }

            var discoveredAllocationIds = await db.PaymentAllocations.AsNoTracking()
                .Where(x => x.PaymentId == paymentId).Select(x => x.InvoiceId).Distinct().ToListAsync(cancellationToken);
            await LockInvoicesAsync(tenantId, discoveredAllocationIds, cancellationToken);
            await LockPaymentAsync(tenantId, paymentId, cancellationToken);
            await LockPaymentAttemptAsync(tenantId, discoveredAttempt.Id, cancellationToken);
            db.ChangeTracker.Clear();

            var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken);
            var attempt = await db.PaymentAttempts.SingleOrDefaultAsync(x => x.Id == discoveredAttempt.Id, cancellationToken);
            if (payment is null || attempt is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new WebhookProcessingResponse(false, "MissingPayment", paymentId, "The payment or mapped attempt no longer exists.");
            }

            var allocations = await db.PaymentAllocations.Where(x => x.PaymentId == payment.Id).ToListAsync(cancellationToken);
            var invoiceIds = allocations.Select(x => x.InvoiceId).Distinct().ToArray();
            var invoices = await db.Invoices.Where(x => invoiceIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
            var duplicateAfterLock = await db.ReconciliationRecords.AsNoTracking()
                .AnyAsync(x => x.Provider == result.Provider && x.ProviderEventId == canonicalEventId, cancellationToken);
            if (duplicateAfterLock)
            {
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(true, "Duplicate", payment.Id, "The provider event was already processed.");
            }

            // Refunds and voids are not new charges. Record the signed event for
            // finance review and move the attempt to its terminal provider state
            // without crediting or debiting any invoice. Automatic provider-side
            // refund execution remains an owner/finance decision.
            if (result.Kind is PaymentEventKind.Refund or PaymentEventKind.Void)
            {
                var reason = result.Kind == PaymentEventKind.Refund ? "provider_refund" : "provider_void";
                var claimed = await SaveReconciliationAsync(tenantId, result.Provider, canonicalEventId, payment.Id, attempt.Id,
                    ReconciliationStatus.Mismatched,
                    JsonSerializer.Serialize(new
                    {
                        reason,
                        providerEventId = result.ProviderEventId,
                        result.ParentTransactionId,
                        result.RefundedAmount,
                        result.Amount,
                        result.Currency,
                        result.IsVoided,
                        applied = false,
                        reviewRequired = true
                    }, JsonOptions), cancellationToken);
                if (!claimed)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new WebhookProcessingResponse(true, "Duplicate", payment.Id,
                        "The provider event was already recorded.");
                }

                attempt.Status = result.Kind == PaymentEventKind.Refund
                    ? PaymentAttemptStatus.Refunded
                    : PaymentAttemptStatus.Cancelled;
                attempt.UpdatedAt = clock.UtcNow;
                await audit.WriteAsync(tenantId, null, AuditActorType.System,
                    result.Kind == PaymentEventKind.Refund ? "payment.provider_refund_recorded" : "payment.provider_void_recorded",
                    "Payment", payment.Id, null,
                    new { result.ProviderEventId, result.Amount, result.RefundedAmount, result.Currency, reviewRequired = true },
                    null, null, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(true,
                    result.Kind == PaymentEventKind.Refund ? "RefundRecorded" : "VoidRecorded", payment.Id,
                    "The provider refund/void was recorded for finance review without changing invoice balances.");
            }

            if (result.Amount != attempt.Amount || !string.Equals(result.Currency, attempt.Currency, StringComparison.OrdinalIgnoreCase))
            {
                var claimed = await SaveReconciliationAsync(tenantId, result.Provider, canonicalEventId, payment.Id, attempt.Id,
                    ReconciliationStatus.Mismatched,
                    JsonSerializer.Serialize(new { expected = new { attempt.Amount, attempt.Currency }, received = new { result.Amount, result.Currency } }, JsonOptions), cancellationToken);
                if (!claimed)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new WebhookProcessingResponse(true, "Duplicate", payment.Id, "The provider event was already processed.");
                }
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(false, "AmountMismatch", payment.Id, "The provider amount or currency does not match the payment.");
            }

            // Pending is not a terminal decline. Record it and leave the
            // payment/attempt/invoice state unchanged so a later success can
            // still be applied; the state-aware event id prevents this row from
            // suppressing that terminal event.
            if (result.Pending)
            {
                var claimed = await SaveReconciliationAsync(tenantId, result.Provider, canonicalEventId, payment.Id, attempt.Id,
                    ReconciliationStatus.Pending,
                    JsonSerializer.Serialize(new
                    {
                        reason = "provider_pending",
                        providerEventId = result.ProviderEventId,
                        result.Amount,
                        result.Currency,
                        applied = false
                    }, JsonOptions), cancellationToken);
                if (!claimed)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new WebhookProcessingResponse(true, "Duplicate", payment.Id,
                        "The pending provider event was already recorded.");
                }

                attempt.UpdatedAt = clock.UtcNow;
                await audit.WriteAsync(tenantId, null, AuditActorType.System, "payment.provider_status.pending",
                    "PaymentAttempt", attempt.Id, null,
                    new { result.ProviderEventId, result.Amount, result.Currency }, null, null, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(true, "Pending", payment.Id,
                    "The provider has not reported a terminal payment result; no accounting state was changed.");
            }

            var grossAllocated = Money.Round(allocations.Sum(x => x.Amount));
            var reversedAllocated = Money.Round(allocations.Sum(x => x.ReversedAmount));
            var fullyReversed = grossAllocated > 0 && reversedAllocated >= grossAllocated;

            // A payment that was fully reversed is still stored as Completed
            // because reversals never rewrite the original row. Detect the
            // effective reversed state before the duplicate-success branch;
            // otherwise a late provider event is mislabeled as AlreadyPaid and
            // the accounting exception is never surfaced for review.
            if (payment.Status == PaymentStatus.Reversed || fullyReversed)
            {
                var lateSuccess = result.Success;
                var claimed = await SaveReconciliationAsync(tenantId, result.Provider, canonicalEventId, payment.Id, attempt.Id,
                    ReconciliationStatus.Mismatched,
                    JsonSerializer.Serialize(new { reason = lateSuccess ? "late_success_after_full_reversal" : "late_failure_after_full_reversal", lateSuccess, paymentStatus = "Reversed", paymentRecordStatus = payment.Status.ToString(), applied = false, reviewRequired = true }, JsonOptions), cancellationToken);
                if (!claimed)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new WebhookProcessingResponse(true, "Duplicate", payment.Id, "The provider event was already processed.");
                }
                attempt.ProviderEventId = canonicalEventId;
                attempt.Status = lateSuccess ? PaymentAttemptStatus.Succeeded : PaymentAttemptStatus.Failed;
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(false, lateSuccess ? "ReversedLateSuccess" : "ReversedLateFailure", payment.Id,
                    "The payment is fully reversed; the late provider event was recorded for review without accounting changes.");
            }

            if (payment.Status == PaymentStatus.Completed)
            {
                // A different successful transaction id for the same order is
                // a possible double capture, not a duplicate callback. Surface
                // it for finance review instead of silently returning
                // AlreadyPaid.
                var sameTransaction = !string.IsNullOrWhiteSpace(attempt.ProviderEventId) &&
                    string.Equals(attempt.ProviderEventId, result.ProviderEventId, StringComparison.Ordinal);
                if (!sameTransaction)
                {
                    var duplicateClaimed = await SaveReconciliationAsync(tenantId, result.Provider, canonicalEventId,
                        payment.Id, attempt.Id, ReconciliationStatus.Mismatched,
                        JsonSerializer.Serialize(new
                        {
                            reason = "duplicate_charge",
                            originalProviderEventId = attempt.ProviderEventId,
                            receivedProviderEventId = result.ProviderEventId,
                            result.Amount,
                            result.Currency,
                            reviewRequired = true
                        }, JsonOptions), cancellationToken);
                    if (!duplicateClaimed)
                    {
                        await transaction.RollbackAsync(cancellationToken);
                        return new WebhookProcessingResponse(true, "Duplicate", payment.Id,
                            "The provider event was already processed.");
                    }

                    await audit.WriteAsync(tenantId, null, AuditActorType.System, "payment.provider_duplicate_charge",
                        "Payment", payment.Id, null,
                        new { OriginalProviderEventId = attempt.ProviderEventId, ReceivedProviderEventId = result.ProviderEventId, result.Amount, result.Currency },
                        null, null, cancellationToken);
                    await db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return new WebhookProcessingResponse(false, "DuplicateCharge", payment.Id,
                        "A different successful provider transaction was received for an already completed payment; it was recorded for finance review.");
                }

                var claimed = await SaveReconciliationAsync(tenantId, result.Provider, canonicalEventId, payment.Id, attempt.Id,
                    ReconciliationStatus.Matched, "{\"duplicate\":true}", cancellationToken);
                if (!claimed)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new WebhookProcessingResponse(true, "Duplicate", payment.Id, "The provider event was already processed.");
                }
                attempt.ProviderEventId = canonicalEventId;
                attempt.Status = PaymentAttemptStatus.Succeeded;
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(true, "AlreadyPaid", payment.Id, null);
            }

            if (!result.Success)
            {
                var claimed = await SaveReconciliationAsync(tenantId, result.Provider, canonicalEventId, payment.Id, attempt.Id,
                    ReconciliationStatus.Matched, "{\"providerSuccess\":false}", cancellationToken);
                if (!claimed)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return new WebhookProcessingResponse(true, "Duplicate", payment.Id, "The provider event was already processed.");
                }
                payment.Status = PaymentStatus.Failed;
                attempt.Status = PaymentAttemptStatus.Failed;
                attempt.ProviderEventId = canonicalEventId;
                await audit.WriteAsync(tenantId, null, AuditActorType.System, "payment.provider_failed",
                    "Payment", payment.Id, null,
                    new { result.ProviderEventId, attempt.Id, result.Amount, result.Currency, reason = "provider_declined" },
                    null, null, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(true, "Failed", payment.Id, "The provider reported a failed payment.");
            }

            string? integrityReason = null;
            if (allocations.Count == 0) integrityReason = "missing_allocations";
            else if (allocations.Any(x => x.Amount <= 0)) integrityReason = "non_positive_allocation";
            else if (Money.Round(allocations.Sum(x => x.Amount)) != Money.Round(payment.Amount)) integrityReason = "allocation_total_mismatch";
            else if (invoiceIds.Except(discoveredAllocationIds).Any()) integrityReason = "allocation_set_changed";
            else if (invoiceIds.Any(id => !invoices.ContainsKey(id))) integrityReason = "missing_invoice";
            else if (allocations.Any(x => invoices[x.InvoiceId].Status is InvoiceStatus.Draft or InvoiceStatus.Void)) integrityReason = "invoice_not_payable";

            if (integrityReason is not null)
            {
                await SaveReconciliationAsync(tenantId, result.Provider, integrityEventId, payment.Id, attempt.Id,
                    ReconciliationStatus.Mismatched,
                    JsonSerializer.Serialize(new { reason = integrityReason, paymentId = payment.Id, allocationCount = allocations.Count, invoiceIds, paymentAmount = payment.Amount, allocationTotal = allocations.Sum(x => x.Amount), reviewRequired = true }, JsonOptions), cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(false, "AllocationIntegrityError", payment.Id,
                    "The payment allocation set is invalid or references an unavailable invoice; no accounting changes were applied.");
            }

            var overpayments = allocations.Select(a => new { Allocation = a, Invoice = invoices[a.InvoiceId], Balance = Money.Round(invoices[a.InvoiceId].TotalAmount - invoices[a.InvoiceId].PaidAmount) })
                .Where(x => x.Allocation.Amount > x.Balance).ToList();
            if (overpayments.Count > 0)
            {
                await SaveReconciliationAsync(tenantId, result.Provider, overpaymentEventId, payment.Id, attempt.Id,
                    ReconciliationStatus.Mismatched,
                    JsonSerializer.Serialize(new { reason = "overpayment", invoices = overpayments.Select(x => new { invoiceId = x.Invoice.Id, balance = x.Balance, allocation = x.Allocation.Amount }), reviewRequired = true }, JsonOptions), cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new WebhookProcessingResponse(false, "Overpayment", payment.Id, "One or more allocations exceed the locked invoice balance; no accounting changes were applied.");
            }

            var successClaimed = await SaveReconciliationAsync(tenantId, result.Provider, canonicalEventId, payment.Id, attempt.Id,
                ReconciliationStatus.Matched, "{\"providerSuccess\":true}", cancellationToken);
            if (!successClaimed)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new WebhookProcessingResponse(true, "Duplicate", payment.Id, "The provider event was already processed.");
            }
            var cachedBefore = invoices.ToDictionary(x => x.Key, x => x.Value.PaidAmount);
            var expectedPaid = await db.PaymentAllocations.AsNoTracking()
                .Where(x => invoiceIds.Contains(x.InvoiceId))
                .GroupBy(x => x.InvoiceId)
                .Select(g => new { InvoiceId = g.Key, Paid = g.Sum(x => x.Amount - x.ReversedAmount) })
                .ToDictionaryAsync(x => x.InvoiceId, x => x.Paid, cancellationToken);
            foreach (var allocation in allocations)
            {
                var invoice = invoices[allocation.InvoiceId];
                var derived = Money.Round(Math.Max(0m, expectedPaid.GetValueOrDefault(invoice.Id)));
                var expectedBefore = Money.Round(cachedBefore[invoice.Id] + allocation.Amount);
                if (expectedBefore != derived)
                {
                    await audit.WriteAsync(tenantId, null, AuditActorType.System,
                        "invoice.paid_amount.drift_corrected", "Invoice", invoice.Id,
                        new { PaidAmount = cachedBefore[invoice.Id], Expected = expectedBefore },
                        new { PaidAmount = derived, PaymentId = payment.Id }, null, null, cancellationToken);
                }

                invoice.PaidAmount = derived;
                invoice.Status = invoice.Status == InvoiceStatus.Void
                    ? InvoiceStatus.Void
                    : derived <= 0
                        ? InvoiceStatus.Issued
                        : derived < invoice.TotalAmount
                            ? InvoiceStatus.PartiallyPaid
                            : InvoiceStatus.Paid;
            }

            payment.Status = PaymentStatus.Completed;
            payment.PaidAt = clock.UtcNow;
            attempt.Status = PaymentAttemptStatus.Succeeded;
            attempt.ProviderEventId = canonicalEventId;
            await audit.WriteAsync(tenantId, null, AuditActorType.System, "payment.completed",
                "Payment", payment.Id, null,
                new { result.ProviderEventId, attempt.Id, payment.Amount, payment.Currency, Provider = result.Provider },
                null, null, cancellationToken);
            await outbox.EnqueueAsync(tenantId, "PaymentCompleted", "Payment", payment.Id,
                new { payment.Id, payment.Amount, Provider = result.Provider }, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new WebhookProcessingResponse(true, "Completed", payment.Id, null);
        }
        catch (PostgresException exception) when (
            boundTenantId.HasValue &&
            exception.SqlState == PostgresErrorCodes.UniqueViolation &&
            exception.ConstraintName == "i_x_reconciliation_records_tenant_id_provider_provider_event_id")
        {
            await transaction.RollbackAsync(CancellationToken.None);
            await transaction.DisposeAsync();
            db.ChangeTracker.Clear();

            await using var recoveryTransaction = await unitOfWork.BeginAsync(CancellationToken.None);
            await BindTenantAsync(boundTenantId.Value, CancellationToken.None);
            tenantContext.SetTenant(boundTenantId.Value, 0, []);

            var canonical = await db.ReconciliationRecords.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Provider == result.Provider && x.ProviderEventId == canonicalEventId, CancellationToken.None);
            if (canonical is not null)
            {
                await recoveryTransaction.CommitAsync(CancellationToken.None);
                return new WebhookProcessingResponse(true, "Duplicate", canonical.PaymentId,
                    "The provider event was already processed.");
            }

            var derivedRows = await db.ReconciliationRecords.AsNoTracking()
                .Where(x => x.Provider == result.Provider && (x.ProviderEventId == overpaymentEventId || x.ProviderEventId == integrityEventId))
                .ToListAsync(CancellationToken.None);
            if (derivedRows.Count == 1 && derivedRows[0].ProviderEventId == overpaymentEventId)
            {
                await recoveryTransaction.CommitAsync(CancellationToken.None);
                return new WebhookProcessingResponse(false, "Overpayment", derivedRows[0].PaymentId,
                    "An overpayment exception was already recorded for this provider event.");
            }

            if (derivedRows.Count == 1 && derivedRows[0].ProviderEventId == integrityEventId)
            {
                await recoveryTransaction.CommitAsync(CancellationToken.None);
                return new WebhookProcessingResponse(false, "AllocationIntegrityError", derivedRows[0].PaymentId,
                    "An allocation integrity exception was already recorded for this provider event.");
            }

            await recoveryTransaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> RepairInvoicePaidAmountAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        if (invoiceId == Guid.Empty)
        {
            throw new DomainException("INVOICE_NOT_FOUND", "Invoice not found.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        return await unitOfWork.ExecuteWithRetryAsync(async token =>
        {
            await using var transaction = await unitOfWork.BeginAsync(token);
            await LockInvoicesAsync(tenantId, [invoiceId], token);
            var invoice = await db.Invoices.SingleOrDefaultAsync(x => x.Id == invoiceId, token)
                ?? throw new DomainException("INVOICE_NOT_FOUND", "Invoice not found.");
            if (invoice.Status is InvoiceStatus.Draft or InvoiceStatus.Void)
            {
                await transaction.CommitAsync(token);
                return false;
            }

            var derived = Money.Round(await db.PaymentAllocations.AsNoTracking()
                .Where(x => x.InvoiceId == invoiceId)
                .Join(db.Payments.AsNoTracking().Where(p =>
                        p.Status == PaymentStatus.Completed || p.Status == PaymentStatus.Reversed),
                    a => a.PaymentId, p => p.Id, (a, _) => a)
                .SumAsync(a => a.Amount - a.ReversedAmount, token));
            var expectedStatus = derived <= 0
                ? InvoiceStatus.Issued
                : derived < invoice.TotalAmount
                    ? InvoiceStatus.PartiallyPaid
                    : InvoiceStatus.Paid;
            var cached = Money.Round(invoice.PaidAmount);
            var statusBefore = invoice.Status;
            if (cached == derived && statusBefore == expectedStatus)
            {
                await transaction.CommitAsync(token);
                return false;
            }

            invoice.PaidAmount = derived;
            invoice.Status = expectedStatus;
            invoice.UpdatedAt = clock.UtcNow;
            await audit.WriteAsync(tenantId, null, AuditActorType.System,
                "invoice.paid_amount.drift_corrected", "Invoice", invoice.Id,
                new { PaidAmount = cached, Status = statusBefore.ToString() },
                new { PaidAmount = derived, Status = expectedStatus.ToString(), Source = "scheduled_repair" },
                null, null, token);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return true;
        }, cancellationToken);
    }

    public async Task<WebhookProcessingResponse> ReconcilePaymentAttemptAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        if (attemptId == Guid.Empty)
        {
            throw new DomainException("INVALID_PAYMENT_ATTEMPT", "A payment attempt ID is required.");
        }
        if (!paymentProvider.IsConfigured)
        {
            throw new ProviderNotConfiguredException(paymentProvider.Name);
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var attempt = await db.PaymentAttempts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == attemptId && x.TenantId == tenantId, cancellationToken)
            ?? throw new DomainException("PAYMENT_ATTEMPT_NOT_FOUND", "Payment attempt not found.");
        if (!string.Equals(attempt.Provider, paymentProvider.Name, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("UNKNOWN_PAYMENT_PROVIDER", "This payment attempt does not belong to the configured provider.");
        }
        if (attempt.Status is PaymentAttemptStatus.Cancelled or PaymentAttemptStatus.Refunded)
        {
            throw new DomainException("PAYMENT_ATTEMPT_NOT_RECONCILABLE", "Cancelled or refunded attempts cannot be reconciled as new charges.");
        }

        // Provider I/O occurs before opening any accounting transaction. Only a
        // provider-authenticated terminal result is fed into the same locked,
        // idempotent accounting path used by verified webhooks.
        var status = await paymentProvider.GetStatusAsync(attempt.ProviderOrderId, cancellationToken);
        if (!string.Equals(status.Provider, attempt.Provider, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(status.ProviderOrderId, attempt.ProviderOrderId, StringComparison.Ordinal))
        {
            throw new DomainException("PAYMENT_PROVIDER_STATUS_MISMATCH", "The provider status response did not match the requested payment attempt.");
        }
        if (!string.Equals(status.Currency, attempt.Currency, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("PAYMENT_PROVIDER_STATUS_MISMATCH",
                "The provider status response currency did not match the payment attempt.");
        }
        if (!string.IsNullOrWhiteSpace(status.MerchantOrderId) &&
            attempt.PaymentId is { } expectedPaymentId &&
            !string.Equals(status.MerchantOrderId, expectedPaymentId.ToString("N"), StringComparison.Ordinal))
        {
            throw new DomainException("PAYMENT_PROVIDER_STATUS_MISMATCH",
                "The provider status response merchant reference did not match the payment attempt.");
        }

        var normalizedStatus = status.Status.Trim().ToLowerInvariant();
        if (normalizedStatus is "pending" or "processing" or "unknown")
        {
            var eventId = $"reconcile:{attempt.Id:N}:pending";
            await RecordProviderPendingStatusAsync(tenantId, attempt, eventId, status.Status, cancellationToken);
            return new WebhookProcessingResponse(true, "Pending", attempt.PaymentId,
                "The provider has not reported a terminal payment result; no accounting state was changed.");
        }

        if (normalizedStatus is "refunded" or "partially_refunded" or "voided" or "void")
        {
            var kind = normalizedStatus is "voided" or "void" ? PaymentEventKind.Void : PaymentEventKind.Refund;
            var reviewResult = new PaymentWebhookResult(
                true,
                attempt.Provider,
                $"reconcile:{attempt.Id:N}:{normalizedStatus}",
                attempt.ProviderOrderId,
                status.Amount,
                status.Currency,
                false,
                JsonSerializer.Serialize(new { source = "provider_status_query", status = status.Status }, JsonOptions),
                false,
                kind,
                status.RefundedAmount,
                kind == PaymentEventKind.Void,
                null,
                status.MerchantOrderId);
            return await ProcessVerifiedPaymentResultAsync(reviewResult, cancellationToken);
        }

        var succeeded = normalizedStatus is "paid" or "succeeded" or "success" or "completed";
        var failed = normalizedStatus is "failed" or "declined" or "cancelled" or "canceled";
        if (!succeeded && !failed)
        {
            throw new DomainException("UNKNOWN_PAYMENT_PROVIDER_STATUS", "The provider returned an unsupported payment status.");
        }

        var syntheticResult = new PaymentWebhookResult(
            true,
            attempt.Provider,
            $"reconcile:{attempt.Id:N}:{normalizedStatus}",
            attempt.ProviderOrderId,
            status.Amount,
            status.Currency,
            succeeded,
            JsonSerializer.Serialize(new { source = "provider_status_query", status = status.Status }, JsonOptions));
        return await ProcessVerifiedPaymentResultAsync(syntheticResult, cancellationToken);
    }

    private Task RecordProviderPendingStatusAsync(
        Guid tenantId,
        PaymentAttempt attempt,
        string eventId,
        string providerStatus,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteWithRetryAsync(
            token => RecordProviderPendingStatusOnceAsync(tenantId, attempt, eventId, providerStatus, token),
            cancellationToken);

    private async Task RecordProviderPendingStatusOnceAsync(
        Guid tenantId,
        PaymentAttempt attempt,
        string eventId,
        string providerStatus,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        var trackedAttempt = await db.PaymentAttempts.SingleOrDefaultAsync(x => x.Id == attempt.Id, cancellationToken);
        if (trackedAttempt is not null)
        {
            trackedAttempt.UpdatedAt = clock.UtcNow;
        }
        var existing = await db.ReconciliationRecords.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Provider == attempt.Provider && x.ProviderEventId == eventId, cancellationToken);
        if (existing is null)
        {
            var record = new ReconciliationRecord
            {
                TenantId = tenantId,
                Provider = attempt.Provider,
                ProviderEventId = eventId,
                PaymentId = attempt.PaymentId,
                PaymentAttemptId = attempt.Id,
                Status = ReconciliationStatus.Pending,
                DetailsJson = JsonSerializer.Serialize(new { source = "provider_status_query", status = providerStatus }, JsonOptions),
                CreatedAt = clock.UtcNow,
                UpdatedAt = clock.UtcNow
            };
            db.ReconciliationRecords.Add(record);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, null, AuditActorType.System, "payment.provider_status.pending",
                "PaymentAttempt", attempt.Id, null, new { provider = attempt.Provider, status = providerStatus },
                null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (trackedAttempt is not null)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    public Task<ReceiptResponse> CreateReceiptAsync(Guid paymentId, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteWithRetryAsync(token => CreateReceiptOnceAsync(paymentId, token), cancellationToken);

    private async Task<ReceiptResponse> CreateReceiptOnceAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // Lock the payment first; concurrent receipt requests then observe the
            // receipt created by the winner instead of racing the unique index.
            await LockPaymentAsync(tenantId, paymentId, cancellationToken);
            db.ChangeTracker.Clear();

            var existing = await db.Receipts.AsNoTracking().SingleOrDefaultAsync(x => x.PaymentId == paymentId, cancellationToken);
            if (existing is not null)
            {
                var existingResponse = ToResponse(existing);
                await transaction.CommitAsync(cancellationToken);
                return existingResponse;
            }

            var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
                ?? throw new DomainException("PAYMENT_NOT_FOUND", "Payment not found.");
            if (payment.Status != PaymentStatus.Completed)
            {
                throw new DomainException("PAYMENT_NOT_COMPLETED", "A receipt can only be issued for a completed payment.");
            }

            var student = await db.Students.AsNoTracking().SingleAsync(x => x.Id == payment.StudentId, cancellationToken);
            var allocations = await db.PaymentAllocations.AsNoTracking().Where(x => x.PaymentId == paymentId).ToListAsync(cancellationToken);
            var invoiceIds = allocations.Select(x => x.InvoiceId).ToList();
            var invoices = await db.Invoices.AsNoTracking().Where(x => invoiceIds.Contains(x.Id)).ToListAsync(cancellationToken);
            var gross = Money.Round(allocations.Sum(x => x.Amount));
            var reversed = Money.Round(allocations.Sum(x => x.ReversedAmount));
            var net = Money.Round(Math.Max(0m, gross - reversed));
            if (allocations.Count == 0 || gross <= 0)
            {
                throw new DomainException("RECEIPT_NOT_AVAILABLE",
                    "A receipt cannot be issued because the payment has no retained allocation.");
            }
            if (reversed >= gross)
            {
                throw new DomainException("PAYMENT_FULLY_REVERSED",
                    "A receipt cannot be issued for a fully reversed payment.");
            }

            var now = clock.UtcNow;
            var receiptNumber = await sequences.NextFormattedAsync("receipt", "RCP", cancellationToken);

            var snapshot = JsonSerializer.Serialize(new
            {
                payment = new
                {
                    payment.Number,
                    GrossAmount = gross,
                    ReversedAmount = reversed,
                    NetAmount = net,
                    payment.Currency,
                    payment.Method,
                    payment.Status,
                    payment.PaidAt,
                    ReversalWatermark = reversed > 0 ? "PartiallyReversed" : null
                },
                student = new { student.StudentCode, student.FullName },
                invoices = invoices.Select(x => new { x.Number, x.TotalAmount, x.PaidAmount, x.Status }),
                allocations = allocations.Select(x => new { x.InvoiceId, x.Amount, x.ReversedAmount })
            }, JsonOptions);

            var receipt = new Receipt
            {
                TenantId = payment.TenantId,
                PaymentId = payment.Id,
                ReceiptNumber = receiptNumber,
                IssuedAt = now,
                IssuedByUserId = userId,
                SnapshotJson = snapshot,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Receipts.Add(receipt);
            await audit.WriteAsync(payment.TenantId, userId, AuditActorType.User, "receipt.issued", "Receipt", receipt.Id,
                null, new { receipt.ReceiptNumber, payment.Id }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            var response = ToResponse(receipt);
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<ExpenseResponse> CreateExpenseAsync(CreateExpenseRequest request, CancellationToken cancellationToken)
    {
        Money.RequirePositive(request.Amount, "Expense amount");
        Money.RequireScale(request.Amount, "Expense amount");
        if (string.IsNullOrWhiteSpace(request.Category))
        {
            throw new DomainException("EXPENSE_CATEGORY_REQUIRED", "Expense category is required.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;
        var expense = new Expense
        {
            TenantId = tenantId,
            Category = request.Category.Trim(),
            Vendor = Clean(request.Vendor),
            ExpenseDate = request.ExpenseDate,
            Amount = Money.Round(request.Amount),
            Currency = Money.Currency,
            Status = ExpenseStatus.Recorded,
            Notes = Clean(request.Notes),
            CreatedByUserId = userId,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Expenses.Add(expense);
        await audit.WriteAsync(tenantId, userId, AuditActorType.User, "expense.recorded", "Expense", expense.Id,
            null, new { expense.Category, expense.Amount }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(expense);
    }

    public async Task<PagedResult<ExpenseResponse>> ListExpensesAsync(string? cursor, int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 100);
        var page = PageCursor.Decode(cursor);
        var query = db.Expenses.AsNoTracking();
        if (page is { } p)
        {
            query = query.Where(x => x.CreatedAt < p.CreatedAt || (x.CreatedAt == p.CreatedAt && x.Id.CompareTo(p.Id) < 0));
        }

        var rows = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        var expenses = rows.Take(limit).ToList();
        var next = hasMore && expenses.Count > 0 ? PageCursor.Encode(expenses[^1].CreatedAt, expenses[^1].Id) : null;
        return new PagedResult<ExpenseResponse>(expenses.Select(ToResponse).ToList(), next);
    }

    public Task<ReconciliationResponse> RecordReconciliationAsync(ReconciliationRequest request, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteWithRetryAsync(token => RecordReconciliationOnceAsync(request, token), cancellationToken);

    private async Task<ReconciliationResponse> RecordReconciliationOnceAsync(ReconciliationRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Provider) || string.IsNullOrWhiteSpace(request.ProviderEventId))
        {
            throw new DomainException("INVALID_RECONCILIATION", "Provider and provider event id are required.");
        }

        var status = EnumValues.ParseRequired<ReconciliationStatus>(request.Status);
        var details = string.IsNullOrWhiteSpace(request.DetailsJson) ? "{}" : request.DetailsJson;
        try
        {
            using var _ = JsonDocument.Parse(details);
        }
        catch (JsonException)
        {
            throw new DomainException("INVALID_JSON", "DetailsJson must contain valid JSON.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // Serialize the idempotency claim so a concurrent duplicate request
            // returns the existing record instead of failing on the unique index.
            await db.Database.ExecuteSqlRawAsync(
                "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
                [$"reconciliation:{tenantId:N}:{request.Provider.Trim()}:{request.ProviderEventId.Trim()}"],
                cancellationToken);

            var existing = await db.ReconciliationRecords.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Provider == request.Provider && x.ProviderEventId == request.ProviderEventId, cancellationToken);
            if (existing is not null)
            {
                var existingResponse = ToResponse(existing);
                await transaction.CommitAsync(cancellationToken);
                return existingResponse;
            }

            if (request.PaymentId is { } paymentId && !await db.Payments.AnyAsync(x => x.Id == paymentId, cancellationToken))
            {
                throw new DomainException("PAYMENT_NOT_FOUND", "Payment not found.");
            }
            if (request.PaymentAttemptId is { } attemptId && !await db.PaymentAttempts.AnyAsync(x => x.Id == attemptId, cancellationToken))
            {
                throw new DomainException("PAYMENT_ATTEMPT_NOT_FOUND", "Payment attempt not found.");
            }

            var record = new ReconciliationRecord
            {
                TenantId = tenantId,
                Provider = request.Provider.Trim(),
                ProviderEventId = request.ProviderEventId.Trim(),
                PaymentId = request.PaymentId,
                PaymentAttemptId = request.PaymentAttemptId,
                Status = status,
                DetailsJson = details,
                ResolvedAt = status == ReconciliationStatus.Resolved ? now : null,
                ResolvedByUserId = status == ReconciliationStatus.Resolved ? userId : null,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.ReconciliationRecords.Add(record);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "reconciliation.recorded", "ReconciliationRecord", record.Id,
                null, new { record.Provider, record.ProviderEventId, record.Status }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            var response = ToResponse(record);
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<PaymentResponse> LoadPaymentResponseAsync(Payment payment, CancellationToken cancellationToken)
    {
        var allocations = await db.PaymentAllocations.AsNoTracking().Where(x => x.PaymentId == payment.Id).ToListAsync(cancellationToken);
        var invoiceIds = allocations.Select(x => x.InvoiceId).Distinct().ToList();
        var invoiceNumbers = await db.Invoices.AsNoTracking().Where(x => invoiceIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Number, cancellationToken);
        var names = await StudentNamesAsync([payment.StudentId], cancellationToken);
        return ToResponse(payment, names.GetValueOrDefault(payment.StudentId, string.Empty), allocations, invoiceNumbers);
    }

    private async Task LockInvoicesAsync(Guid tenantId, IReadOnlyCollection<Guid> invoiceIds, CancellationToken cancellationToken)
    {
        if (invoiceIds.Count == 0)
        {
            return;
        }

        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "SELECT 1 FROM finance.invoices WHERE tenant_id = @TenantId AND id = ANY(@Ids) ORDER BY id FOR UPDATE",
            new { TenantId = tenantId, Ids = invoiceIds.ToArray() },
            db.Database.CurrentTransaction?.GetDbTransaction(),
            cancellationToken: cancellationToken));
    }

    private async Task LockPaymentAsync(Guid tenantId, Guid paymentId, CancellationToken cancellationToken)
    {
        await ExecuteLockAsync(
            "SELECT 1 FROM finance.payments WHERE tenant_id = @TenantId AND id = @Id FOR UPDATE",
            new { TenantId = tenantId, Id = paymentId }, cancellationToken);
    }

    private async Task LockPaymentAttemptAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken)
    {
        await ExecuteLockAsync(
            "SELECT 1 FROM finance.payment_attempts WHERE tenant_id = @TenantId AND id = @Id FOR UPDATE",
            new { TenantId = tenantId, Id = attemptId }, cancellationToken);
    }

    private async Task ExecuteLockAsync(string sql, object parameters, CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await connection.ExecuteAsync(new CommandDefinition(sql, parameters,
            db.Database.CurrentTransaction?.GetDbTransaction(), cancellationToken: cancellationToken));
    }

    private async Task<bool> SaveReconciliationAsync(
        Guid tenantId,
        string provider,
        string providerEventId,
        Guid paymentId,
        Guid attemptId,
        ReconciliationStatus status,
        string detailsJson,
        CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        var insertedId = await connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            """
            INSERT INTO finance.reconciliation_records
                (id, tenant_id, provider, provider_event_id, payment_id, payment_attempt_id, status, details_json, created_at, updated_at)
            VALUES
                (@Id, @TenantId, @Provider, @ProviderEventId, @PaymentId, @PaymentAttemptId, @Status, CAST(@DetailsJson AS jsonb), @Now, @Now)
            ON CONFLICT (tenant_id, provider, provider_event_id) DO NOTHING
            RETURNING id
            """,
            new
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Provider = provider,
                ProviderEventId = providerEventId,
                PaymentId = paymentId,
                PaymentAttemptId = attemptId,
                Status = status.ToString(),
                DetailsJson = detailsJson,
                Now = clock.UtcNow
            },
            db.Database.CurrentTransaction?.GetDbTransaction(), cancellationToken: cancellationToken));
        return insertedId.HasValue;
    }

    private static string DerivedEventId(string prefix, string provider, string providerEventId)
    {
        var input = Encoding.UTF8.GetBytes($"{provider}:{providerEventId}");
        var digest = Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant()[..32];
        return $"{prefix}:{digest}";
    }

    private async Task BindTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, true)", [tenantId.ToString()], cancellationToken);
    }

    private async Task<Dictionary<Guid, string>> StudentNamesAsync(IEnumerable<Guid> studentIds, CancellationToken cancellationToken)
    {
        var ids = studentIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.Students.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.FullName, cancellationToken);
    }

    private void ApplyPaymentToInvoices(
        IReadOnlyDictionary<Guid, Invoice> invoices,
        IReadOnlyCollection<AllocationRequest> allocations)
    {
        foreach (var allocation in allocations)
        {
            var invoice = invoices[allocation.InvoiceId];
            invoice.PaidAmount = Money.Round(invoice.PaidAmount + allocation.Amount);
            invoice.Status = invoice.PaidAmount >= invoice.TotalAmount ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;
        }
    }

    private InvoiceResponse ToResponse(Invoice invoice, string? studentName, IReadOnlyCollection<InvoiceLine> lines)
    {
        var balance = Money.Round(invoice.TotalAmount - invoice.PaidAmount);
        var isOverdue = invoice.Status is not (InvoiceStatus.Paid or InvoiceStatus.Void)
            && balance > 0
            && invoice.DueDate < clock.TodayUtc;
        return new InvoiceResponse(
            invoice.Id, invoice.Number, invoice.StudentId, studentName, invoice.IssueDate, invoice.DueDate,
            invoice.Currency, invoice.Subtotal, invoice.TotalAmount, invoice.PaidAmount, balance,
            invoice.Status.ToString(), isOverdue,
            lines.OrderBy(x => x.SortOrder)
                .Select(x => new InvoiceLineResponse(x.Id, x.Description, x.Quantity, x.UnitAmount, x.LineAmount))
                .ToList());
    }

    private static PaymentResponse ToResponse(
        Payment payment,
        string studentName,
        IReadOnlyCollection<PaymentAllocation> allocations,
        IReadOnlyDictionary<Guid, string> invoiceNumbers)
    {
        var gross = allocations.Count == 0 ? payment.Amount : allocations.Sum(x => x.Amount);
        var reversed = allocations.Sum(x => x.ReversedAmount);
        var effectiveAmount = Math.Max(0m, gross - reversed);
        var effectiveStatus = payment.Status switch
        {
            PaymentStatus.Completed when gross > 0 && reversed >= gross => PaymentStatus.Reversed,
            PaymentStatus.Reversed when reversed < gross => PaymentStatus.Completed,
            _ => payment.Status
        };
        return new PaymentResponse(
            payment.Id, payment.Number, payment.StudentId, studentName, Money.Round(effectiveAmount), payment.Currency,
            payment.Method.ToString(), payment.Source.ToString(), effectiveStatus.ToString(), payment.PaidAt,
            allocations.Select(x => new AllocationResponse(
                x.InvoiceId,
                invoiceNumbers.GetValueOrDefault(x.InvoiceId, string.Empty),
                Money.Round(x.Amount - x.ReversedAmount))).ToList());
    }

    private static ReceiptResponse ToResponse(Receipt receipt) =>
        new(receipt.Id, receipt.ReceiptNumber, receipt.PaymentId, receipt.IssuedAt, receipt.SnapshotJson);

    private static ExpenseResponse ToResponse(Expense expense) =>
        new(expense.Id, expense.Category, expense.Vendor, expense.ExpenseDate, expense.Amount,
            expense.Currency, expense.Status.ToString(), expense.Notes);

    private static ReconciliationResponse ToResponse(ReconciliationRecord record) =>
        new(record.Id, record.Provider, record.ProviderEventId, record.Status.ToString(), record.PaymentId,
            record.DetailsJson, record.ResolvedAt);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
