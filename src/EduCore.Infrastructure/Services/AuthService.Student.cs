using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Auth;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed partial class AuthService
{
    public async Task<TokenResponse> ActivateStudentAsync(
        ActivateStudentRequest request,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        EnsureJwtConfigured();
        passwordPolicy.Validate(request.Password);

        var username = request.Username.Trim();
        var now = clock.UtcNow;
        Student student;
        User user;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            student = await db.Students.IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.StudentCode == username, cancellationToken)
                ?? throw new DomainException("STUDENT_INVITE_INVALID", "اسم المستخدم أو رابط التفعيل غير صحيح.");

            if (student.UserId is not null)
            {
                throw new DomainException("STUDENT_ALREADY_ACTIVE", "الحساب اتفعل قبل كده. سجّل الدخول باسم المستخدم.");
            }

            if (student.ActivationExpiresAt is null || student.ActivationExpiresAt <= now ||
                string.IsNullOrWhiteSpace(student.ActivationTokenHash) ||
                !string.Equals(student.ActivationTokenHash, tokens.HashToken(request.Token), StringComparison.Ordinal))
            {
                throw new DomainException("STUDENT_INVITE_INVALID", "رابط التفعيل منتهي أو غير صحيح. اطلب رابط جديد من المدرس.");
            }

            var email = StudentPortalEmail(student.Id);
            if (await db.Users.IgnoreQueryFilters().AnyAsync(x => x.NormalizedEmail == email, cancellationToken))
            {
                throw new DomainException("EMAIL_EXISTS", "An account with that email already exists. Sign in instead.");
            }

            user = new User
            {
                Email = email,
                NormalizedEmail = email,
                PasswordHash = passwords.Hash(request.Password),
                FullName = student.FullName,
                Status = UserStatus.Active,
                EmailConfirmed = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);

            await db.Database.ExecuteSqlRawAsync("""
                SELECT set_config('app.current_user_id', {0}, true)
                """, [user.Id.ToString()], cancellationToken);
            tenantContext.SetUser(user.Id, false);
            await SetDbTenantContextAsync(student.TenantId, cancellationToken);

            var permissions = PermissionCatalog.ForRole(MembershipRole.Student).ToList();
            db.Memberships.Add(new Membership
            {
                TenantId = student.TenantId,
                UserId = user.Id,
                Role = MembershipRole.Student,
                Status = MembershipStatus.Active,
                Permissions = permissions,
                PermissionsVersion = 1,
                AcceptedAt = now
            });
            student.UserId = user.Id;
            student.ActivationTokenHash = null;
            student.ActivationExpiresAt = null;
            tenantContext.SetTenant(student.TenantId, 1, permissions);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(student.TenantId, user.Id, AuditActorType.User, "auth.student.activated", "Student", student.Id,
                null, new { student.StudentCode }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return await IssueApiTokensAsync(new TokenLoginRequest(user.Email, request.Password, student.TenantId), ip, userAgent, cancellationToken);
    }

    public async Task<TokenResponse> IssueStudentApiTokensAsync(
        StudentTokenLoginRequest request,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        var username = request.Username.Trim();
        var student = await db.Students.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.StudentCode == username, cancellationToken)
            ?? throw new DomainException("INVALID_CREDENTIALS", "اسم المستخدم أو كلمة المرور غير صحيحين.");
        if (student.UserId is null)
        {
            throw new DomainException("STUDENT_NOT_ACTIVE", "الحساب لسه متفعلش. افتح رابط الدعوة الأول.");
        }

        var user = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == student.UserId, cancellationToken)
            ?? throw new DomainException("INVALID_CREDENTIALS", "اسم المستخدم أو كلمة المرور غير صحيحين.");

        return await IssueApiTokensAsync(
            new TokenLoginRequest(user.Email, request.Password, request.TenantId ?? student.TenantId),
            ip, userAgent, cancellationToken);
    }

    internal static string StudentPortalEmail(Guid studentId) =>
        $"stu-{studentId:N}@students.educore.local";
}
