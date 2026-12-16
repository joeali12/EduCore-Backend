using System.Text.RegularExpressions;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Auth;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using EduCore.Domain.Subscriptions;
using EduCore.Domain.Tenancy;
using EduCore.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed partial class AuthService
{
    public async Task<TokenResponse> WelcomeSignupAsync(
        WelcomeSignupRequest request,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        EnsureJwtConfigured();
        passwordPolicy.Validate(request.Password);

        var email = NormalizeEmail(request.Email);
        var tenantType = EnumValues.ParseRequired<TenantType>(request.Type);
        var now = clock.UtcNow;
        var slug = BuildSlug(request.WorkspaceName);

        User user;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (await db.Users.IgnoreQueryFilters().AnyAsync(x => x.NormalizedEmail == email, cancellationToken))
            {
                throw new DomainException("EMAIL_EXISTS", "An account with that email already exists. Sign in instead.");
            }

            if (await db.Tenants.IgnoreQueryFilters().AnyAsync(x => x.Slug == slug, cancellationToken))
            {
                slug = $"{slug}-{Guid.NewGuid():N}"[..Math.Min(80, slug.Length + 9)];
            }

            user = new User
            {
                Email = request.Email.Trim(),
                NormalizedEmail = email,
                PasswordHash = passwords.Hash(request.Password),
                FullName = request.FullName.Trim(),
                Status = UserStatus.Active,
                EmailConfirmed = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);

            await db.Database.ExecuteSqlRawAsync("""
                SELECT set_config('app.current_user_id', {0}, true),
                       set_config('app.is_platform_operator', 'true', true)
                """, [user.Id.ToString()], cancellationToken);
            tenantContext.SetUser(user.Id, true);

            var tenant = new Tenant
            {
                Name = request.WorkspaceName.Trim(),
                Slug = slug,
                Type = tenantType,
                Status = TenantStatus.Active,
                TimeZoneId = "Africa/Cairo",
                AcademicYearStartMonth = 9,
                AcademicYearStartDay = 1,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(cancellationToken);
            await SetDbTenantContextAsync(tenant.Id, cancellationToken);

            db.Memberships.Add(new Membership
            {
                TenantId = tenant.Id,
                UserId = user.Id,
                Role = MembershipRole.Owner,
                Status = MembershipStatus.Active,
                Permissions = PermissionCatalog.ForRole(MembershipRole.Owner).ToList(),
                PermissionsVersion = 1,
                AcceptedAt = now,
                CreatedAt = now,
                UpdatedAt = now
            });

            var plan = await db.SubscriptionPlans.IgnoreQueryFilters()
                .FirstAsync(x => x.Code == "starter", cancellationToken);
            var periodStart = DateOnly.FromDateTime(now.UtcDateTime);
            db.TenantSubscriptions.Add(new TenantSubscription
            {
                TenantId = tenant.Id,
                PlanId = plan.Id,
                Status = SubscriptionStatus.Active,
                CurrentPeriodStart = periodStart,
                CurrentPeriodEnd = periodStart.AddMonths(1),
                NextBillingDate = periodStart.AddMonths(1),
                CreatedAt = now,
                UpdatedAt = now
            });

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenant.Id, user.Id, AuditActorType.User, "auth.welcome.signup", "Tenant", tenant.Id,
                null, new { tenant.Name, tenant.Slug, tenant.Type }, Hashing.Optional(ip), null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            if (db.Database.CurrentTransaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }

        db.ChangeTracker.Clear();
        tenantContext.SetUser(user.Id, false);
        return await IssueApiTokensAsync(new TokenLoginRequest(email, request.Password), ip, userAgent, cancellationToken);
    }

    private static string BuildSlug(string workspaceName)
    {
        var slug = Regex.Replace(workspaceName.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        if (string.IsNullOrWhiteSpace(slug))
        {
            slug = "workspace";
        }

        return $"{slug}-{Guid.NewGuid():N}"[..Math.Min(80, slug.Length + 9)];
    }
}
