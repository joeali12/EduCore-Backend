using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Finance;
using EduCore.Contracts.Learning;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Finance;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

/// <summary>
/// F6 monthly fee collect for Owner/Secretary: invoice + cash payment + optional guardian message.
/// Center Teachers (including owner act-as) are blocked.
/// </summary>
public sealed class F6CollectService(
    EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IFinanceService finance,
    INotificationService notifications,
    IAuditWriter audit,
    IClock clock) : IF6CollectService
{
    public async Task<F6CollectResponse> CollectAsync(
        F6CollectRequest request,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (await TeacherScope.IsTeacherAsync(db, tenantContext, cancellationToken))
        {
            throw new DomainException("FORBIDDEN", "Center teachers cannot run F6 collect. Use an owner or secretary session.");
        }

        var isOwner = await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Owner, cancellationToken);
        var isSecretary = await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Secretary, cancellationToken);
        if (!isOwner && !isSecretary)
        {
            throw new DomainException("FORBIDDEN", "Only an owner or secretary can run F6 collect.");
        }

        if (request.Amount <= 0)
        {
            throw new DomainException("INVALID_AMOUNT", "Collect amount must be greater than zero.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var actorId = TenantScope.RequireActor(tenantContext);
        var student = await db.Students.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StudentId, cancellationToken)
            ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");

        var groupId = request.GroupId;
        if (groupId is null)
        {
            groupId = await db.Enrollments.AsNoTracking()
                .Where(x => x.StudentId == student.Id && x.Status == EnrollmentStatus.Active)
                .OrderByDescending(x => x.EnrolledAt)
                .Select(x => (Guid?)x.GroupId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (groupId is { } gid && !await db.Groups.AnyAsync(x => x.Id == gid, cancellationToken))
        {
            throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        }

        var monthStart = new DateOnly(request.BillingMonth.Year, request.BillingMonth.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var monthLabel = monthStart.ToString("yyyy-MM");
        var session = string.Equals(request.BillingKind, "Session", StringComparison.OrdinalIgnoreCase);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        Guid invoiceId;
        if (session)
        {
            var created = await finance.CreateInvoiceAsync(new CreateInvoiceRequest(
                student.Id,
                groupId,
                today,
                today,
                [new InvoiceLineRequest($"حصة {today:yyyy-MM-dd}", 1, request.Amount)],
                request.Notes ?? $"F6 session {today:yyyy-MM-dd}"), cancellationToken);
            invoiceId = created.Id;
        }
        else
        {
            var openInvoice = await db.Invoices.AsNoTracking()
                .Where(x => x.StudentId == student.Id &&
                            (x.Status == InvoiceStatus.Issued || x.Status == InvoiceStatus.PartiallyPaid) &&
                            x.IssueDate >= monthStart &&
                            x.IssueDate <= monthEnd &&
                            x.TotalAmount > x.PaidAmount)
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (openInvoice is null)
            {
                var created = await finance.CreateInvoiceAsync(new CreateInvoiceRequest(
                    student.Id,
                    groupId,
                    monthStart,
                    monthEnd,
                    [new InvoiceLineRequest($"Tuition {monthLabel}", 1, request.Amount)],
                    request.Notes ?? $"F6 collect {monthLabel}"), cancellationToken);
                invoiceId = created.Id;
            }
            else
            {
                invoiceId = openInvoice.Id;
                var balance = openInvoice.TotalAmount - openInvoice.PaidAmount;
                if (balance < request.Amount)
                {
                    throw new DomainException("INVALID_AMOUNT", "Collect amount exceeds the open invoice balance for this month.");
                }
            }
        }

        var payment = await finance.CreatePaymentAsync(
            new CreatePaymentRequest(
                student.Id,
                request.Amount,
                "Cash",
                [new AllocationRequest(invoiceId, request.Amount)],
                request.Notes ?? (session ? $"F6 session {today:yyyy-MM-dd}" : $"F6 {monthLabel}")),
            idempotencyKey,
            cancellationToken);

        Guid? signalId = null;
        Guid? notificationId = null;
        if (request.SendParentMessage)
        {
            if (groupId is null)
            {
                throw new DomainException("GROUP_REQUIRED", "A group is required to notify a guardian from F6 collect.");
            }

            var channel = request.Channel?.Trim() ?? "WhatsApp";
            var recipient = channel.Equals("Email", StringComparison.OrdinalIgnoreCase)
                ? student.GuardianEmail
                : student.GuardianPhone;
            if (string.IsNullOrWhiteSpace(recipient))
            {
                throw new DomainException("GUARDIAN_CONTACT_MISSING", "Student has no guardian contact for the selected channel.");
            }

            var signal = new GroupOperationalSignal
            {
                TenantId = tenantId,
                GroupId = groupId.Value,
                StudentId = student.Id,
                SignalType = "fee",
                Severity = "Info",
                Title = $"F6 collect {monthLabel}",
                Detail = $"Collected {request.Amount:0.##} for {monthLabel}.",
                SuggestedMessage =
                    $"تم تحصيل مصروفات شهر {monthLabel} بمبلغ {request.Amount:0.##}. شكراً لتعاونكم.",
                CreatedByUserId = actorId,
                CreatedAt = clock.UtcNow,
                UpdatedAt = clock.UtcNow
            };
            db.GroupOperationalSignals.Add(signal);
            await audit.WriteAsync(tenantId, actorId, AuditActorType.User,
                "group.operational_signal.created", "GroupOperationalSignal", signal.Id,
                null, new { signal.GroupId, signal.StudentId, signal.SignalType, Source = "F6" }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            signalId = signal.Id;

            notificationId = await notifications.QueueAsync(new QueueNotificationRequest(
                channel,
                recipient,
                "f6.collect",
                $"تحصيل {monthLabel}",
                signal.SuggestedMessage!,
                student.Id,
                signal.Id), cancellationToken);
        }

        await audit.WriteAsync(tenantId, actorId, AuditActorType.User, "finance.f6.collect", "Payment", payment.Id,
            null, new { invoiceId, payment.Id, signalId, notificationId, monthLabel }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return new F6CollectResponse(invoiceId, payment.Id, notificationId, signalId, payment.Status);
    }
}
