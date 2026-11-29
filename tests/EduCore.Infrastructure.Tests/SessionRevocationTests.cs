using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Subscriptions;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class SessionRevocationTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Password_reset_revokes_all_active_sessions()
    {
        var (tenantId, userId, email, password) = await SeedActiveUserAsync("reset.sessions@example.test");
        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context);

        var first = (await service.LoginAsync(new LoginRequest(email, password), "127.0.0.1", "a", CancellationToken.None)).Session!;
        var second = (await service.LoginAsync(new LoginRequest(email, password), "127.0.0.1", "b", CancellationToken.None)).Session!;
        Assert.NotEqual(first.SessionToken, second.SessionToken);

        var rawToken = "session-revocation-reset-token";
        await postgres.ExecuteAsync("""
            INSERT INTO identity.password_reset_tokens
                (id,user_id,token_hash,expires_at,created_at,updated_at)
            VALUES (@id,@user,@hash,now()+interval '30 minutes',now(),now())
            """, new
        {
            id = Guid.NewGuid(),
            user = userId,
            hash = new OpaqueTokenService().HashToken(rawToken)
        });

        await service.ResetPasswordAsync(rawToken, "A-brand-new-long-password-9", CancellationToken.None);

        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM identity.sessions WHERE user_id=@user AND revoked_at IS NULL",
            new { user = userId }));
        Assert.Null(await service.ResolveSessionAsync(first.SessionToken, CancellationToken.None));
        Assert.Null(await service.ResolveSessionAsync(second.SessionToken, CancellationToken.None));
        Assert.True(tenantId != Guid.Empty);
    }

    [Fact]
    public async Task Account_lockout_revokes_all_active_sessions()
    {
        var (_, userId, email, password) = await SeedActiveUserAsync("lockout.sessions@example.test");
        var loginContext = new TenantContext();
        await using var loginDb = postgres.CreateAppContext(loginContext);
        var loginService = CreateAuthService(loginDb, loginContext);
        var session = (await loginService.LoginAsync(new LoginRequest(email, password), null, null, CancellationToken.None)).Session!;

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var context = new TenantContext();
            await using var db = postgres.CreateAppContext(context);
            var service = CreateAuthService(db, context);
            var rejected = await Assert.ThrowsAsync<DomainException>(() =>
                service.LoginAsync(new LoginRequest(email, "Wrong-password-123"), null, null, CancellationToken.None));
            Assert.Equal("INVALID_CREDENTIALS", rejected.Code);
        }

        Assert.True(await postgres.ReadAsync<bool>(
            "SELECT lockout_ends_at IS NOT NULL FROM identity.users WHERE id=@id", new { id = userId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM identity.sessions WHERE user_id=@user AND revoked_at IS NULL",
            new { user = userId }));

        var resolveContext = new TenantContext();
        await using var resolveDb = postgres.CreateAppContext(resolveContext);
        Assert.Null(await CreateAuthService(resolveDb, resolveContext)
            .ResolveSessionAsync(session.SessionToken, CancellationToken.None));
    }

    [Fact]
    public async Task Platform_disable_revokes_all_active_sessions()
    {
        var (_, userId, email, password) = await SeedActiveUserAsync("disable.sessions@example.test");
        var operatorId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,'not-used','Platform Operator','Active',true,0,now(),now());
            INSERT INTO identity.platform_operators
                (id,user_id,status,created_at,updated_at)
            VALUES (@op,@id,'Active',now(),now());
            """, new
        {
            id = operatorId,
            email = $"operator-{operatorId:N}@educore.test",
            op = Guid.NewGuid()
        });

        var userContext = new TenantContext();
        await using var userDb = postgres.CreateAppContext(userContext);
        var userService = CreateAuthService(userDb, userContext);
        var session = (await userService.LoginAsync(new LoginRequest(email, password), null, null, CancellationToken.None)).Session!;

        var operatorContext = new TenantContext();
        operatorContext.SetUser(operatorId, isPlatformOperator: true);
        await using var operatorDb = postgres.CreateAppContext(operatorContext);
        var operatorService = CreateAuthService(operatorDb, operatorContext);

        var disabled = await operatorService.DisableAccountAsync(userId, operatorId, CancellationToken.None);
        Assert.Equal(userId, disabled.UserId);
        Assert.True(disabled.RevokedSessionCount >= 1);
        Assert.Equal("Disabled", await postgres.ReadAsync<string>(
            "SELECT status FROM identity.users WHERE id=@id", new { id = userId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM identity.sessions WHERE user_id=@user AND revoked_at IS NULL",
            new { user = userId }));

        var resolveContext = new TenantContext();
        await using var resolveDb = postgres.CreateAppContext(resolveContext);
        Assert.Null(await CreateAuthService(resolveDb, resolveContext)
            .ResolveSessionAsync(session.SessionToken, CancellationToken.None));
        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM platform.audit_logs
            WHERE action='auth.account.disabled' AND entity_id=@user
            """, new { user = userId }));
    }

    [Fact]
    public async Task Resolve_session_denies_and_clears_sessions_for_a_locked_account()
    {
        var (_, userId, email, password) = await SeedActiveUserAsync("locked.resolve@example.test");
        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context);
        var session = (await service.LoginAsync(new LoginRequest(email, password), null, null, CancellationToken.None)).Session!;

        // Simulate a lockout that left a session row active (pre-fix race /
        // legacy path). Resolve must still fail closed and clear leftovers.
        await postgres.ExecuteAsync("""
            UPDATE identity.users
            SET lockout_ends_at = now() + interval '15 minutes', failed_login_count = 0
            WHERE id = @id
            """, new { id = userId });

        // Use a fresh DbContext so the lockout write is not masked by the
        // tracked user entity from LoginAsync.
        var resolveContext = new TenantContext();
        await using var resolveDb = postgres.CreateAppContext(resolveContext);
        var resolveService = CreateAuthService(resolveDb, resolveContext);
        Assert.Null(await resolveService.ResolveSessionAsync(session.SessionToken, CancellationToken.None));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM identity.sessions WHERE user_id=@user AND revoked_at IS NULL",
            new { user = userId }));
    }

    private async Task<(Guid TenantId, Guid UserId, string Email, string Password)> SeedActiveUserAsync(string email)
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const string password = "A-long-enough-password-1";
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,
                 academic_year_start_day,created_at,updated_at)
            VALUES (@tenant,'Session Revocation Tenant',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,now(),now());
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@user,@email,@email,@hash,'Session User','Active',true,0,now(),now());
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@membership,@user,'Owner','Active',1,'[]'::jsonb,now(),@tenant,now(),now())
            """, new
        {
            tenant = tenantId,
            slug = $"sr{tenantId:N}"[..12],
            user = userId,
            email,
            hash = new PasswordService().Hash(password),
            membership = Guid.NewGuid()
        });
        return (tenantId, userId, email, password);
    }

    private AuthService CreateAuthService(EduCoreDbContext db, TenantContext context)
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AuthOptions());
        var webAuthnOptions = Microsoft.Extensions.Options.Options.Create(new WebAuthnOptions { BypassForDevelopment = true });
        return new AuthService(db, options, webAuthnOptions, postgres.Clock,
            new PasswordService(), new OpaqueTokenService(),
            new JwtAccessTokenService(options),
            new PasswordPolicy(options),
            new NoEmailProvider(), new AuditWriter(db, postgres.Clock),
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

    private sealed class NoEmailProvider : IEmailProvider
    {
        public string Name => "test";
        public bool IsConfigured => true;
        public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody,
            CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderSendResult(true, true, Guid.NewGuid().ToString("N"), null));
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
