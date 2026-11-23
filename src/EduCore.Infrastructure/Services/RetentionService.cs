using System.Text.Json;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Platform;
using EduCore.Domain.Academic;
using EduCore.Domain.Attendance;
using EduCore.Domain.Common;
using EduCore.Domain.Exams;
using EduCore.Domain.Finance;
using EduCore.Domain.Learning;
using EduCore.Domain.Platform;
using EduCore.Domain.Tenancy;
using EduCore.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Services;

internal static class RetentionSchedule
{
    public static bool IsEligible(
        DateOnly activityDate,
        DateOnly tenantToday,
        int academicYearStartMonth,
        int academicYearStartDay,
        int monthsAfterAcademicYearEnd)
    {
        if (academicYearStartMonth is < 1 or > 12 || academicYearStartDay < 1 ||
            academicYearStartDay > DateTime.DaysInMonth(2000, academicYearStartMonth) ||
            monthsAfterAcademicYearEnd < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(academicYearStartMonth),
                "The academic year start and retention period must be valid.");
        }

        var startYear = activityDate.Year;
        if (activityDate < AcademicYearStart(startYear, academicYearStartMonth, academicYearStartDay))
        {
            startYear--;
        }

        var nextAcademicYear = AcademicYearStart(startYear + 1, academicYearStartMonth, academicYearStartDay);
        var academicYearEnd = nextAcademicYear.AddDays(-1);
        var retainedThrough = academicYearEnd.AddMonths(monthsAfterAcademicYearEnd);
        return tenantToday > retainedThrough;
    }

    private static DateOnly AcademicYearStart(int year, int month, int day) =>
        new(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));
}

public sealed class RetentionService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IBackgroundJobQueue jobs,
    IUnitOfWork unitOfWork,
    IObjectStorage storage,
    IOptions<RetentionOptions> options,
    IClock clock) : IRetentionService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> LegalHoldEntityTypes = new(StringComparer.Ordinal)
    {
        "Student", "Group", "ClassSession", "Enrollment", "AttendanceRecord",
        "Exam", "ExamQuestion", "ExamMark", "ExamPrintAssignment", "FileObject",
        "VideoAsset", "AiJob", "Session", "IdempotencyRecord", "Notification",
        "AuditLog", "Invoice", "Payment", "PaymentAttempt", "ReconciliationRecord",
        "Receipt", "Reversal", "Expense"
    };

    public async Task<IReadOnlyList<RetentionPolicyResponse>> ListPoliciesAsync(CancellationToken cancellationToken)
    {
        // The global fallback is visible to tenants; tenant-specific rows are
        // still restricted by the RLS policy.
        var policies = await db.RetentionPolicies.IgnoreQueryFilters().AsNoTracking()
            .OrderBy(x => x.DataClass)
            .ToListAsync(cancellationToken);
        return policies.Select(ToResponse).ToList();
    }

    public async Task<RetentionPolicyResponse> CreatePolicyAsync(CreateRetentionPolicyRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.DataClass) || request.DataClass.Length > 80)
        {
            throw new DomainException("INVALID_DATA_CLASS", "A valid data class is required.");
        }
        if (request.RetentionMonths is < 1 or > 600)
        {
            throw new DomainException("INVALID_RETENTION_MONTHS", "Retention months must be between 1 and 600.");
        }
        if (request.TenantId is null && !tenantContext.IsPlatformOperator)
        {
            throw new DomainException("TENANT_REQUIRED", "Only a platform operator may create a global retention policy.");
        }
        if (request.TenantId is { } requestedTenant &&
            !tenantContext.IsPlatformOperator &&
            requestedTenant != tenantContext.TenantId)
        {
            throw new DomainException("TENANT_MISMATCH", "A tenant policy can only be created for the active tenant.");
        }

        var dataClass = NormalizeClass(request.DataClass, allowFinancial: true);

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            if (request.TenantId is { } targetTenant)
            {
                if (tenantContext.IsPlatformOperator)
                {
                    var tenantExists = await db.Tenants.IgnoreQueryFilters()
                        .AnyAsync(x => x.Id == targetTenant, cancellationToken);
                    if (!tenantExists)
                    {
                        throw new DomainException("TENANT_NOT_FOUND", "Tenant not found.");
                    }
                }

                await db.Database.ExecuteSqlRawAsync(
                    "SELECT set_config('app.current_tenant_id', {0}, true)",
                    [targetTenant.ToString()], cancellationToken);
                tenantContext.SetTenant(targetTenant, 0, []);
            }

            var existing = await db.RetentionPolicies.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.DataClass == dataClass && x.TenantId == request.TenantId, cancellationToken);
            if (existing is not null)
            {
                existing.RetentionMonths = request.RetentionMonths;
                existing.Enabled = request.Enabled;
            }
            else
            {
                existing = new RetentionPolicy
                {
                    TenantId = request.TenantId,
                    DataClass = dataClass,
                    RetentionMonths = request.RetentionMonths,
                    Enabled = request.Enabled,
                    CreatedAt = clock.UtcNow,
                    UpdatedAt = clock.UtcNow
                };
                db.RetentionPolicies.Add(existing);
            }

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(existing.TenantId, tenantContext.UserId,
                tenantContext.IsPlatformOperator ? AuditActorType.PlatformOperator : AuditActorType.User,
                "retention.policy.upserted", "RetentionPolicy", existing.Id,
                null, new { existing.DataClass, existing.RetentionMonths, existing.Enabled }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(existing);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<IReadOnlyList<LegalHoldResponse>> ListLegalHoldsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        EnsurePlatformOperator();
        await SetLegalHoldTenantAsync(tenantId, cancellationToken);
        var holds = await db.LegalHolds.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.AppliedAt)
            .ToListAsync(cancellationToken);
        return holds.Select(ToResponse).ToList();
    }

    public async Task<LegalHoldResponse> CreateLegalHoldAsync(CreateLegalHoldRequest request, CancellationToken cancellationToken)
    {
        EnsurePlatformOperator();
        if (request.TenantId == Guid.Empty || request.EntityId == Guid.Empty)
        {
            throw new DomainException("INVALID_LEGAL_HOLD", "Tenant and entity IDs are required.");
        }
        var entityType = request.EntityType?.Trim() ?? string.Empty;
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (!LegalHoldEntityTypes.Contains(entityType) || reason.Length is < 5 or > 2000)
        {
            throw new DomainException("INVALID_LEGAL_HOLD", "Choose a supported entity type and provide a reason of 5 to 2000 characters.");
        }

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            await SetLegalHoldTenantAsync(request.TenantId, cancellationToken);
            if (entityType is "FileObject" or "VideoAsset")
            {
                var fileId = entityType == "FileObject"
                    ? request.EntityId
                    : await db.VideoAssets.Where(x => x.TenantId == request.TenantId && x.Id == request.EntityId)
                        .Select(x => (Guid?)x.FileObjectId).SingleOrDefaultAsync(cancellationToken);
                if (fileId is { } protectedFileId)
                {
                    await db.Database.ExecuteSqlRawAsync(
                        "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
                        [$"retention-file:{request.TenantId:N}:{protectedFileId:N}"], cancellationToken);
                }
            }
            if (!await LegalHoldTargetExistsAsync(request.TenantId, entityType, request.EntityId, cancellationToken))
            {
                throw new DomainException("LEGAL_HOLD_TARGET_NOT_FOUND", "The selected record does not exist in that tenant.");
            }

            var existing = await db.LegalHolds.SingleOrDefaultAsync(x =>
                x.TenantId == request.TenantId && x.EntityType == entityType &&
                x.EntityId == request.EntityId && x.ReleasedAt == null, cancellationToken);
            if (existing is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return ToResponse(existing);
            }

            var hold = new LegalHold
            {
                TenantId = request.TenantId,
                EntityType = entityType,
                EntityId = request.EntityId,
                Reason = reason,
                AppliedByUserId = TenantScope.RequireUser(tenantContext),
                AppliedAt = clock.UtcNow
            };
            db.LegalHolds.Add(hold);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(request.TenantId, tenantContext.UserId, AuditActorType.PlatformOperator,
                "retention.legal_hold.applied", entityType, request.EntityId, null,
                new { hold.Id, hold.Reason }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(hold);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<LegalHoldResponse> ReleaseLegalHoldAsync(Guid holdId, CancellationToken cancellationToken)
    {
        EnsurePlatformOperator();
        if (holdId == Guid.Empty)
        {
            throw new DomainException("INVALID_LEGAL_HOLD", "A legal hold ID is required.");
        }

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            var hold = await db.LegalHolds.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.Id == holdId, cancellationToken)
                ?? throw new DomainException("LEGAL_HOLD_NOT_FOUND", "Legal hold not found.");
            if (hold.TenantId is not { } tenantId)
            {
                throw new DomainException("INVALID_LEGAL_HOLD", "Only tenant-scoped legal holds can be released through this endpoint.");
            }
            await SetLegalHoldTenantAsync(tenantId, cancellationToken);
            hold = await db.LegalHolds.SingleAsync(x => x.Id == holdId, cancellationToken);
            if (hold.ReleasedAt is null)
            {
                hold.ReleasedByUserId = TenantScope.RequireUser(tenantContext);
                hold.ReleasedAt = clock.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
                await audit.WriteAsync(tenantId, tenantContext.UserId, AuditActorType.PlatformOperator,
                    "retention.legal_hold.released", hold.EntityType, hold.EntityId,
                    new { hold.Id, hold.Reason }, null, null, null, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(hold);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private void EnsurePlatformOperator()
    {
        if (!tenantContext.IsPlatformOperator)
        {
            throw new DomainException("PLATFORM_OPERATOR_REQUIRED", "Only a platform operator may manage legal holds.");
        }
    }

    private async Task SetLegalHoldTenantAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (tenantId == Guid.Empty || !await db.Tenants.IgnoreQueryFilters().AnyAsync(x => x.Id == tenantId, cancellationToken))
        {
            throw new DomainException("TENANT_NOT_FOUND", "Tenant not found.");
        }
        await db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.current_tenant_id', {0}, true)", [tenantId.ToString()], cancellationToken);
        tenantContext.SetTenant(tenantId, 0, []);
    }

    private async Task<bool> LegalHoldTargetExistsAsync(Guid tenantId, string type, Guid id, CancellationToken cancellationToken) => type switch
    {
        "Student" => await db.Students.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Group" => await db.Groups.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "ClassSession" => await db.ClassSessions.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Enrollment" => await db.Enrollments.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "AttendanceRecord" => await db.AttendanceRecords.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Exam" => await db.Exams.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "ExamQuestion" => await db.ExamQuestions.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "ExamMark" => await db.ExamMarks.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "ExamPrintAssignment" => await db.ExamPrintAssignments.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "FileObject" => await db.FileObjects.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "VideoAsset" => await db.VideoAssets.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "AiJob" => await db.AiJobs.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Session" => await db.Sessions.IgnoreQueryFilters().AnyAsync(x => x.ActiveTenantId == tenantId && x.Id == id, cancellationToken),
        "IdempotencyRecord" => await db.IdempotencyRecords.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Notification" => await db.Notifications.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "AuditLog" => await db.AuditLogs.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Invoice" => await db.Invoices.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Payment" => await db.Payments.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "PaymentAttempt" => await db.PaymentAttempts.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "ReconciliationRecord" => await db.ReconciliationRecords.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Receipt" => await db.Receipts.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Reversal" => await db.Reversals.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        "Expense" => await db.Expenses.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken),
        _ => false
    };

    public async Task<RetentionRunResponse> RunAsync(RetentionRunRequest request, CancellationToken cancellationToken)
    {
        var dataClass = NormalizeClass(request.DataClass, allowFinancial: true);
        if (dataClass == "financial" && !options.Value.FinancialDeletionEnabled)
        {
            throw new DomainException("FINANCIAL_DELETION_BLOCKED",
                "Financial and accounting records are not automatically deleted. Legal and accounting review is required.");
        }
        var tenantId = request.TenantId ?? tenantContext.TenantId
            ?? throw new DomainException("TENANT_REQUIRED", "A platform operator must specify the target tenant for a retention run.");
        if (!tenantContext.IsPlatformOperator && tenantId != tenantContext.TenantId)
        {
            throw new DomainException("TENANT_MISMATCH", "Retention runs can only target the active tenant.");
        }

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        var run = new RetentionRun
        {
            TenantId = tenantId,
            DataClass = dataClass,
            DryRun = request.DryRun,
            Status = RetentionRunStatus.Running,
            StartedAt = clock.UtcNow
        };
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.current_tenant_id', {0}, true)",
                [tenantId.ToString()], cancellationToken);
            tenantContext.SetTenant(tenantId, 0, []);

            var policies = await db.RetentionPolicies.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.DataClass == dataClass && (x.TenantId == null || x.TenantId == tenantId))
                .ToListAsync(cancellationToken);
            var policy = policies.FirstOrDefault(x => x.TenantId == tenantId) ?? policies.FirstOrDefault(x => x.TenantId == null);
            if (policy is not null && !policy.Enabled)
            {
                throw new DomainException("RETENTION_POLICY_DISABLED", "The retention policy is disabled.");
            }

            var months = policy?.RetentionMonths ?? DefaultMonths(dataClass);
            if (months is < 1 or > 600)
            {
                throw new DomainException("INVALID_RETENTION_MONTHS", "The effective retention period must be between 1 and 600 months.");
            }
            var cutoff = clock.UtcNow.AddMonths(-months);
            Tenant? tenant = null;
            DateOnly tenantToday = default;
            if (dataClass is "students" or "ordinary")
            {
                tenant = await db.Tenants.IgnoreQueryFilters()
                    .SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken)
                    ?? throw new DomainException("TENANT_NOT_FOUND", "Tenant not found.");
                var timeZone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZoneId);
                tenantToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, timeZone).DateTime);
                // A student has an individual academic-year boundary, so the run
                // timestamp is recorded instead of pretending a single age
                // cutoff represents every tenant's academic year.
                cutoff = clock.UtcNow;
            }
            run.CutoffAt = cutoff;

            db.RetentionRuns.Add(run);
            await db.SaveChangesAsync(cancellationToken);

            var affected = dataClass switch
            {
                "ordinary" => await HandleOrdinaryAsync(tenantId, tenant!, tenantToday, months, request.DryRun, cancellationToken),
                "students" => await HandleStudentsAsync(tenantId, tenant!, tenantToday, months, request.DryRun, cancellationToken),
                "audit" => await HandleAuditAsync(tenantId, cutoff, request.DryRun, cancellationToken),
                "ai_raw" => await HandleAiRawAsync(tenantId, cutoff, request.DryRun, cancellationToken),
                "sessions" => await HandleSessionsAsync(tenantId, cutoff, request.DryRun, cancellationToken),
                "idempotency" => await HandleIdempotencyAsync(tenantId, cutoff, request.DryRun, cancellationToken),
                "notifications" => await HandleNotificationsAsync(tenantId, cutoff, request.DryRun, cancellationToken),
                "financial" => throw new DomainException("FINANCIAL_DELETION_REQUIRES_PROCEDURE",
                    "Financial records require a reviewed manual procedure and are not processed by the retention job."),
                _ => throw new DomainException("UNKNOWN_DATA_CLASS", $"Unsupported data class '{dataClass}'.")
            };

            run.Status = RetentionRunStatus.Completed;
            run.AffectedCount = affected;
            run.CompletedAt = clock.UtcNow;
            run.DetailsJson = JsonSerializer.Serialize(new
            {
                dataClass,
                months,
                cutoff,
                affected,
                dryRun = request.DryRun,
                academicYearStartMonth = tenant?.AcademicYearStartMonth,
                academicYearStartDay = tenant?.AcademicYearStartDay
            }, JsonOptions);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, tenantContext.UserId,
                tenantContext.IsPlatformOperator ? AuditActorType.PlatformOperator : AuditActorType.User,
                "retention.run.completed", "RetentionRun", run.Id,
                null, new { run.DataClass, run.DryRun, run.AffectedCount }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(run);
        }
        catch (Exception ex)
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
            catch
            {
                // The original failure is the actionable error.
            }

            await transaction.DisposeAsync();

            // The failed transaction rolled back the run row. Record the failure
            // in a fresh transaction with the tenant context set explicitly so
            // RLS accepts the audit trail and the row cannot leak across tenants.
            try
            {
                db.Entry(run).State = EntityState.Added;
                run.Status = RetentionRunStatus.Failed;
                run.CompletedAt = clock.UtcNow;
                run.DetailsJson = JsonSerializer.Serialize(new { error = ex.Message, dryRun = request.DryRun }, JsonOptions);

                await using var failureTransaction = await unitOfWork.BeginAsync(CancellationToken.None);
                await db.Database.ExecuteSqlRawAsync(
                    "SELECT set_config('app.current_tenant_id', {0}, true)",
                    [tenantId.ToString()], CancellationToken.None);
                await db.SaveChangesAsync(CancellationToken.None);
                await failureTransaction.CommitAsync(CancellationToken.None);
            }
            catch
            {
                // A failure record is best-effort; the original exception is rethrown.
            }

            throw;
        }
    }

    private async Task<int> HandleStudentsAsync(
        Guid tenantId,
        Tenant tenant,
        DateOnly tenantToday,
        int monthsAfterAcademicYearEnd,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        var query = db.Students.Where(x =>
            x.AnonymizedAt == null &&
            (x.Status == StudentStatus.Archived || x.Status == StudentStatus.Inactive));
        query = query.Where(x => x.TenantId == tenantId);

        var students = await query.ToListAsync(cancellationToken);
        if (students.Count == 0)
        {
            return 0;
        }

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZoneId);
        students = students.Where(student => RetentionSchedule.IsEligible(
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(student.UpdatedAt, timeZone).DateTime),
            tenantToday,
            tenant.AcademicYearStartMonth,
            tenant.AcademicYearStartDay,
            monthsAfterAcademicYearEnd)).ToList();
        if (students.Count == 0)
        {
            return 0;
        }

        var held = await db.LegalHolds
            .Where(x => x.EntityType == "Student" && x.ReleasedAt == null &&
                        students.Select(s => s.Id).Contains(x.EntityId))
            .Select(x => x.EntityId)
            .ToListAsync(cancellationToken);
        students = students.Where(x => !held.Contains(x.Id)).ToList();
        if (dryRun || students.Count == 0)
        {
            return students.Count;
        }

        var now = clock.UtcNow;
        foreach (var student in students)
        {
            student.FullName = "Anonymized student";
            student.GuardianName = null;
            student.GuardianPhone = null;
            student.GuardianEmail = null;
            student.DateOfBirth = null;
            student.Notes = null;
            student.Status = StudentStatus.Archived;
            student.AnonymizedAt = now;
        }

        return students.Count;
    }

    private async Task<int> HandleOrdinaryAsync(
        Guid tenantId,
        Tenant tenant,
        DateOnly tenantToday,
        int monthsAfterAcademicYearEnd,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(tenant.TimeZoneId);
        bool IsEligible(DateTimeOffset activityAt) => RetentionSchedule.IsEligible(
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(activityAt, timeZone).DateTime),
            tenantToday, tenant.AcademicYearStartMonth, tenant.AcademicYearStartDay,
            monthsAfterAcademicYearEnd);

        var protectedIds = await db.LegalHolds.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.ReleasedAt == null &&
                        new[] { "Student", "Group", "ClassSession", "Enrollment", "AttendanceRecord", "Exam", "ExamQuestion", "ExamMark", "ExamPrintAssignment", "FileObject", "VideoAsset" }.Contains(x.EntityType))
            .Select(x => new { x.EntityType, x.EntityId })
            .ToListAsync(cancellationToken);
        var held = protectedIds.Select(x => (x.EntityType, x.EntityId)).ToHashSet();
        bool IsHeld(string type, Guid id) => held.Contains((type, id));

        var groups = await db.Groups.Where(x => x.TenantId == tenantId && x.Status == GroupStatus.Archived)
            .ToListAsync(cancellationToken);
        var archivedGroups = groups.Where(x => IsEligible(x.UpdatedAt) && !IsHeld("Group", x.Id)).ToList();
        var archivedGroupIds = archivedGroups.Select(x => x.Id).ToHashSet();

        var sessions = await db.ClassSessions.Where(x => x.TenantId == tenantId &&
            (x.Status == ClassSessionStatus.Completed || x.Status == ClassSessionStatus.Cancelled)).ToListAsync(cancellationToken);
        var oldSessions = sessions.Where(x => IsEligible(x.UpdatedAt) && !IsHeld("ClassSession", x.Id) &&
            !IsHeld("Group", x.GroupId)).ToList();
        var attendance = await db.AttendanceRecords.Where(x => x.TenantId == tenantId).ToListAsync(cancellationToken);
        var sessionGroups = sessions.ToDictionary(x => x.Id, x => x.GroupId);
        var oldAttendance = attendance.Where(x => IsEligible(x.UpdatedAt) && !IsHeld("AttendanceRecord", x.Id) &&
            !IsHeld("Student", x.StudentId) && !IsHeld("ClassSession", x.ClassSessionId) &&
            (!sessionGroups.TryGetValue(x.ClassSessionId, out var groupId) || !IsHeld("Group", groupId))).ToList();
        var deletableSessions = oldSessions.Where(session =>
            attendance.Where(record => record.ClassSessionId == session.Id).All(oldAttendance.Contains)).ToList();

        var enrollments = await db.Enrollments.Where(x => x.TenantId == tenantId &&
            (x.Status == EnrollmentStatus.Completed || x.Status == EnrollmentStatus.Withdrawn)).ToListAsync(cancellationToken);
        var oldEnrollments = enrollments.Where(x => IsEligible(x.UpdatedAt) && !IsHeld("Enrollment", x.Id) &&
            !IsHeld("Student", x.StudentId) && !IsHeld("Group", x.GroupId)).ToList();

        var exams = await db.Exams.Where(x => x.TenantId == tenantId && x.Status == ExamStatus.Archived).ToListAsync(cancellationToken);
        var oldExams = exams.Where(x => IsEligible(x.UpdatedAt) && !IsHeld("Exam", x.Id) &&
            !IsHeld("Group", x.GroupId)).ToList();
        var oldExamIds = oldExams.Select(x => x.Id).ToHashSet();

        var marks = await db.ExamMarks.Where(x => x.TenantId == tenantId && oldExamIds.Contains(x.ExamId)).ToListAsync(cancellationToken);
        var oldMarks = marks.Where(x => IsEligible(x.UpdatedAt) && !IsHeld("ExamMark", x.Id) &&
            !IsHeld("Student", x.StudentId)).ToList();
        var printAssignments = await db.ExamPrintAssignments
            .Where(x => x.TenantId == tenantId && oldExamIds.Contains(x.ExamId)).ToListAsync(cancellationToken);
        var oldAssignments = printAssignments.Where(x => IsEligible(x.UpdatedAt) &&
            !IsHeld("ExamPrintAssignment", x.Id) && !IsHeld("Student", x.StudentId)).ToList();
        var questions = await db.ExamQuestions
            .Where(x => x.TenantId == tenantId && oldExamIds.Contains(x.ExamId)).ToListAsync(cancellationToken);
        var oldQuestions = questions.Where(x => IsEligible(x.UpdatedAt) && !IsHeld("ExamQuestion", x.Id)).ToList();

        var retainedExamIds = oldExamIds.Where(id =>
            marks.Any(x => x.ExamId == id && !oldMarks.Contains(x)) ||
            printAssignments.Any(x => x.ExamId == id && !oldAssignments.Contains(x)) ||
            questions.Any(x => x.ExamId == id && !oldQuestions.Contains(x))).ToHashSet();
        oldExams = oldExams.Where(x => !retainedExamIds.Contains(x.Id)).ToList();

        var groupCandidateIds = archivedGroupIds;
        var referencedGroups = new HashSet<Guid>();
        referencedGroups.UnionWith(await db.Enrollments.Where(x => x.TenantId == tenantId && groupCandidateIds.Contains(x.GroupId)).Select(x => x.GroupId).Distinct().ToListAsync(cancellationToken));
        referencedGroups.UnionWith(await db.ClassSessions.Where(x => x.TenantId == tenantId && groupCandidateIds.Contains(x.GroupId)).Select(x => x.GroupId).Distinct().ToListAsync(cancellationToken));
        referencedGroups.UnionWith(await db.Exams.Where(x => x.TenantId == tenantId && groupCandidateIds.Contains(x.GroupId)).Select(x => x.GroupId).Distinct().ToListAsync(cancellationToken));
        referencedGroups.UnionWith(await db.VideoAssets.Where(x => x.TenantId == tenantId && x.GroupId != null && groupCandidateIds.Contains(x.GroupId.Value)).Select(x => x.GroupId!.Value).Distinct().ToListAsync(cancellationToken));
        referencedGroups.UnionWith(await db.Invoices.Where(x => x.TenantId == tenantId && x.GroupId != null && groupCandidateIds.Contains(x.GroupId.Value)).Select(x => x.GroupId!.Value).Distinct().ToListAsync(cancellationToken));
        var oldGroups = archivedGroups.Where(x => !referencedGroups.Contains(x.Id)).ToList();

        var files = await db.FileObjects.Where(x => x.TenantId == tenantId && x.Status != FileStatus.Deleted)
            .ToListAsync(cancellationToken);
        var videos = await db.VideoAssets.Where(x => x.TenantId == tenantId).ToListAsync(cancellationToken);
        var videoByFile = videos.ToDictionary(x => x.FileObjectId);
        var oldFiles = files.Where(file => IsEligible(file.UpdatedAt) && !IsHeld("FileObject", file.Id) &&
            (!videoByFile.TryGetValue(file.Id, out var video) ||
             (!IsHeld("VideoAsset", video.Id) && (video.GroupId is null || !IsHeld("Group", video.GroupId.Value)))))
            .ToList();

        var affected = oldAttendance.Count + oldEnrollments.Count +
            deletableSessions.Count + oldMarks.Count + oldAssignments.Count + oldQuestions.Count + oldExams.Count + oldGroups.Count + oldFiles.Count;
        if (dryRun || affected == 0)
        {
            return affected;
        }

        if (oldFiles.Count > 0 && !storage.IsConfigured)
        {
            throw new ProviderNotConfiguredException(storage.Name);
        }

        db.AttendanceRecords.RemoveRange(oldAttendance);
        db.Enrollments.RemoveRange(oldEnrollments);
        db.ClassSessions.RemoveRange(deletableSessions);
        db.ExamMarks.RemoveRange(oldMarks);
        db.ExamPrintAssignments.RemoveRange(oldAssignments);
        db.ExamQuestions.RemoveRange(oldQuestions);
        db.Exams.RemoveRange(oldExams);
        db.Groups.RemoveRange(oldGroups);
        var now = clock.UtcNow;
        foreach (var file in oldFiles)
        {
            videoByFile.TryGetValue(file.Id, out var video);
            var priorStatus = file.Status;
            var priorVideoStatus = video?.Status;
            file.Status = FileStatus.Deleted;
            file.DeletedAt = now;
            if (video is not null)
            {
                video.Status = VideoStatus.Deleted;
            }
            await jobs.EnqueueAsync(tenantId, "file.retention.delete",
                new
                {
                    fileObjectId = file.Id,
                    priorFileStatus = (int)priorStatus,
                    priorVideoStatus = priorVideoStatus is null ? (int?)null : (int)priorVideoStatus.Value
                },
                null, $"file.retention.delete:{file.Id:N}", cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);

        var studentCount = await HandleStudentsAsync(tenantId, tenant, tenantToday,
            monthsAfterAcademicYearEnd, dryRun: false, cancellationToken);
        return affected + studentCount;
    }

    private async Task<int> HandleAuditAsync(Guid? tenantId, DateTimeOffset cutoff, bool dryRun, CancellationToken cancellationToken)
    {
        var query = db.AuditLogs.Where(x => x.CreatedAt < cutoff);
        if (tenantId is { } id)
        {
            query = query.Where(x => x.TenantId == id);
        }
        query = query.Where(x => !db.LegalHolds.Any(hold =>
            hold.TenantId == x.TenantId && hold.ReleasedAt == null &&
            ((hold.EntityType == "AuditLog" && hold.EntityId == x.Id) ||
             (x.EntityId != null && hold.EntityType == x.EntityType && hold.EntityId == x.EntityId))));

        var count = await query.CountAsync(cancellationToken);
        if (!dryRun && count > 0)
        {
            await query.ExecuteDeleteAsync(cancellationToken);
        }

        return count;
    }

    private async Task<int> HandleAiRawAsync(Guid? tenantId, DateTimeOffset cutoff, bool dryRun, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            throw new DomainException("TENANT_REQUIRED", "AI payload retention requires a tenant scope.");
        }

        var query = db.AiJobs.Where(x => x.TenantId == tenantId && x.RetentionDeleteAfter < cutoff &&
            (x.OutputJson != null || x.InputJson != "{}") && !db.LegalHolds.Any(hold =>
                hold.TenantId == x.TenantId && hold.EntityType == "AiJob" &&
                hold.EntityId == x.Id && hold.ReleasedAt == null));
        var count = await query.CountAsync(cancellationToken);
        if (!dryRun && count > 0)
        {
            await query.ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.OutputJson, (string?)null)
                .SetProperty(x => x.InputJson, "{}")
                .SetProperty(x => x.Error, (string?)null), cancellationToken);
        }

        return count;
    }

    private async Task<int> HandleSessionsAsync(Guid? tenantId, DateTimeOffset cutoff, bool dryRun, CancellationToken cancellationToken)
    {
        var query = db.Sessions.IgnoreQueryFilters().Where(x =>
            x.ExpiresAt < cutoff || (x.RevokedAt != null && x.RevokedAt < cutoff));
        if (tenantId is { } id)
        {
            query = query.Where(x => x.ActiveTenantId == id);
            query = query.Where(x => !db.LegalHolds.Any(hold => hold.TenantId == id &&
                hold.EntityType == "Session" && hold.EntityId == x.Id && hold.ReleasedAt == null));
        }

        var count = await query.CountAsync(cancellationToken);
        if (!dryRun && count > 0)
        {
            await query.ExecuteDeleteAsync(cancellationToken);
        }

        return count;
    }

    private async Task<int> HandleIdempotencyAsync(Guid? tenantId, DateTimeOffset cutoff, bool dryRun, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            throw new DomainException("TENANT_REQUIRED", "Idempotency retention requires a tenant scope.");
        }

        var query = db.IdempotencyRecords.Where(x => x.TenantId == tenantId && x.ExpiresAt < cutoff &&
            !db.LegalHolds.Any(hold => hold.TenantId == x.TenantId &&
                hold.EntityType == "IdempotencyRecord" && hold.EntityId == x.Id && hold.ReleasedAt == null));
        var count = await query.CountAsync(cancellationToken);
        if (!dryRun && count > 0)
        {
            await query.ExecuteDeleteAsync(cancellationToken);
        }

        return count;
    }

    private async Task<int> HandleNotificationsAsync(Guid? tenantId, DateTimeOffset cutoff, bool dryRun, CancellationToken cancellationToken)
    {
        if (tenantId is null)
        {
            throw new DomainException("TENANT_REQUIRED", "Notification retention requires a tenant scope.");
        }

        var query = db.Notifications.Where(x => x.TenantId == tenantId &&
            x.CreatedAt < cutoff && (x.Status == NotificationStatus.Sent || x.Status == NotificationStatus.Failed || x.Status == NotificationStatus.Simulated) &&
            !db.LegalHolds.Any(hold => hold.TenantId == x.TenantId &&
                hold.EntityType == "Notification" && hold.EntityId == x.Id && hold.ReleasedAt == null));
        var count = await query.CountAsync(cancellationToken);
        if (!dryRun && count > 0)
        {
            await query.ExecuteDeleteAsync(cancellationToken);
        }

        return count;
    }

    private int DefaultMonths(string dataClass) => dataClass switch
    {
        "ordinary" => options.Value.OrdinaryDataMonthsAfterAcademicYearEnd,
        "students" => options.Value.OrdinaryDataMonthsAfterAcademicYearEnd,
        "audit" => options.Value.AuditMonths,
        "ai_raw" => 1,
        "sessions" => 1,
        "idempotency" => 1,
        "notifications" => 12,
        _ => 12
    };

    private static string NormalizeClass(string value, bool allowFinancial)
    {
        var normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "ordinary" or "educational" or "academic_data" => "ordinary",
            "students" or "student" => "students",
            "audit" or "audit_logs" or "audit-logs" => "audit",
            "ai_raw" or "ai" or "ai_jobs" => "ai_raw",
            "sessions" or "session" => "sessions",
            "idempotency" or "idempotency_records" => "idempotency",
            "notifications" or "notification" => "notifications",
            "financial" or "finance" => allowFinancial
                ? "financial"
                : throw new DomainException("UNKNOWN_DATA_CLASS", "Unsupported data class."),
            _ => throw new DomainException("UNKNOWN_DATA_CLASS", $"Unsupported data class '{value}'.")
        };
    }

    private static RetentionPolicyResponse ToResponse(RetentionPolicy policy) =>
        new(policy.Id, policy.TenantId, policy.DataClass, policy.RetentionMonths, policy.Enabled);

    private static LegalHoldResponse ToResponse(LegalHold hold) =>
        new(hold.Id, hold.TenantId ?? Guid.Empty, hold.EntityType, hold.EntityId, hold.Reason,
            hold.AppliedByUserId, hold.AppliedAt, hold.ReleasedByUserId, hold.ReleasedAt);

    private static RetentionRunResponse ToResponse(RetentionRun run) =>
        new(run.Id, run.DataClass, run.DryRun, run.Status.ToString(), run.CutoffAt, run.AffectedCount,
            run.StartedAt, run.CompletedAt);
}
