using EduCore.Application.Abstractions;
using EduCore.Application.Common;
using EduCore.Contracts.Auth;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

/// <summary>
/// Lets an EducationCenter Owner act as a Teacher in the same tenant
/// (demo admin → teacher workspace) without a second login.
/// </summary>
public sealed class OwnerActAsService(
    EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit)
{
    public const string HeaderName = "X-EduCore-Act-As";

    public async Task<SessionResponse> ApplyAsync(
        SessionResponse session,
        Guid teacherUserId,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.TenantId
            ?? throw new DomainException("TENANT_REQUIRED", "Select a tenant before acting as a teacher.");
        var actorId = tenantContext.RealUserId ?? tenantContext.UserId
            ?? throw new DomainException("AUTHENTICATION_REQUIRED", "An authenticated user is required.");

        if (teacherUserId == Guid.Empty || teacherUserId == actorId)
        {
            throw new DomainException("INVALID_ACT_AS", "Choose a different teacher user to act as.");
        }

        var actorMembership = await db.Memberships.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == tenantId && x.UserId == actorId && x.Status == MembershipStatus.Active,
            cancellationToken)
            ?? throw new DomainException("FORBIDDEN", "Only an active tenant member can act as a teacher.");
        if (actorMembership.Role != MembershipRole.Owner)
        {
            throw new DomainException("OWNER_REQUIRED", "Only the tenant owner can act as a teacher.");
        }

        var teacherMembership = await db.Memberships.AsNoTracking().SingleOrDefaultAsync(x =>
            x.TenantId == tenantId && x.UserId == teacherUserId && x.Status == MembershipStatus.Active,
            cancellationToken)
            ?? throw new DomainException("TEACHER_NOT_FOUND", "Teacher membership was not found in this tenant.");
        if (teacherMembership.Role != MembershipRole.Teacher)
        {
            throw new DomainException("INVALID_ACT_AS", "Act-as is only allowed for users with the Teacher role.");
        }

        var teacher = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == teacherUserId, cancellationToken)
            ?? throw new DomainException("TEACHER_NOT_FOUND", "Teacher user was not found.");
        if (teacher.Status != UserStatus.Active)
        {
            throw new DomainException("TEACHER_NOT_FOUND", "Teacher account is not active.");
        }

        var allowed = PermissionCatalog.AllowedForRole(MembershipRole.Teacher).ToHashSet(StringComparer.Ordinal);
        var permissions = teacherMembership.Permissions
            .Where(allowed.Contains)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (permissions.Count == 0)
        {
            permissions = PermissionCatalog.ForRole(MembershipRole.Teacher).ToList();
        }

        tenantContext.SetActingAs(actorId, teacherUserId);
        tenantContext.SetTenant(tenantId, teacherMembership.PermissionsVersion, permissions);

        await audit.WriteAsync(
            tenantId,
            actorId,
            AuditActorType.User,
            "auth.act_as",
            "User",
            teacherUserId,
            null,
            new { RealUserId = actorId, ActingAsUserId = teacherUserId, teacher.Email },
            null,
            null,
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return session with
        {
            UserId = teacherUserId,
            Email = teacher.Email,
            FullName = teacher.FullName,
            Role = MembershipRole.Teacher.ToString(),
            Permissions = permissions,
            IsPlatformOperator = false,
            RealUserId = actorId,
            ActingAsUserId = teacherUserId,
            ActingAsFullName = teacher.FullName
        };
    }
}
