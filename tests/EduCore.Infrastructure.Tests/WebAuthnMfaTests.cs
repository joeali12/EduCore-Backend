using System.Text;
using System.Text.Json;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Subscriptions;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class WebAuthnMfaTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Platform_operator_login_requires_webauthn_when_bypass_disabled()
    {
        var (userId, email, password) = await SeedPlatformOperatorAsync();
        var service = await CreateAuthServiceAsync(new WebAuthnOptions
        {
            BypassForDevelopment = false,
            AllowTestAuthenticators = true
        });

        var login = await service.LoginAsync(new LoginRequest(email, password), "127.0.0.1", "integration", CancellationToken.None);

        Assert.True(login.MfaRequired);
        Assert.False(string.IsNullOrWhiteSpace(login.MfaToken));
        Assert.True(login.WebAuthnRegistrationRequired);
        Assert.Null(login.Session);
        Assert.Equal(userId, await postgres.ReadAsync<Guid>(
            "SELECT user_id FROM identity.webauthn_challenges WHERE pending_token_hash IS NOT NULL LIMIT 1"));
    }

    [Fact]
    public async Task Tenant_owner_login_does_not_require_webauthn_for_platform_mfa()
    {
        var (_, email, password) = await SeedOwnerAsync();
        var service = await CreateAuthServiceAsync(new WebAuthnOptions { BypassForDevelopment = false });

        var login = await service.LoginAsync(new LoginRequest(email, password), null, null, CancellationToken.None);

        Assert.False(login.MfaRequired);
        Assert.NotNull(login.Session);
    }

    [Fact]
    public async Task Expired_mfa_challenge_is_rejected()
    {
        var (_, email, password) = await SeedPlatformOperatorAsync();
        var clock = new ManualClock(new DateTimeOffset(2026, 11, 11, 12, 0, 0, TimeSpan.Zero));
        var service = await CreateAuthServiceAsync(new WebAuthnOptions
        {
            BypassForDevelopment = false,
            ChallengeMinutes = 5,
            AllowTestAuthenticators = true
        }, clock);

        var login = await service.LoginAsync(new LoginRequest(email, password), null, null, CancellationToken.None);
        clock.Advance(TimeSpan.FromMinutes(6));

        var expired = await Assert.ThrowsAsync<DomainException>(() =>
            service.GetWebAuthnRegisterOptionsAsync(login.MfaToken!, CancellationToken.None));
        Assert.Equal("MFA_EXPIRED", expired.Code);
    }

    [Fact]
    public async Task Test_authenticator_register_and_assert_completes_login()
    {
        var (_, email, password) = await SeedPlatformOperatorAsync();
        var service = await CreateAuthServiceAsync(new WebAuthnOptions
        {
            BypassForDevelopment = false,
            AllowTestAuthenticators = true
        });

        var login = await service.LoginAsync(new LoginRequest(email, password), null, null, CancellationToken.None);
        Assert.True(login.MfaRequired);
        Assert.True(login.WebAuthnRegistrationRequired);

        await service.GetWebAuthnRegisterOptionsAsync(login.MfaToken!, CancellationToken.None);
        var registerJson = JsonSerializer.Serialize(new
        {
            test = true,
            credentialId = Base64Url(Guid.NewGuid().ToByteArray()),
            publicKey = Base64Url(Encoding.UTF8.GetBytes("integration-test-public-key")),
            signCount = 1u
        });
        await service.CompleteWebAuthnRegisterAsync(login.MfaToken!, registerJson, CancellationToken.None);

        await service.GetWebAuthnAssertOptionsAsync(login.MfaToken!, CancellationToken.None);
        var assertJson = JsonSerializer.Serialize(new
        {
            test = true,
            credentialId = JsonDocument.Parse(registerJson).RootElement.GetProperty("credentialId").GetString(),
            signCount = 2u
        });
        var session = await service.CompleteWebAuthnAssertAsync(
            login.MfaToken!, assertJson, "127.0.0.1", "test", CancellationToken.None);

        Assert.False(string.IsNullOrWhiteSpace(session.SessionToken));
        Assert.True(session.Session.IsPlatformOperator);
    }

    private async Task<AuthService> CreateAuthServiceAsync(WebAuthnOptions webAuthn, IClock? clock = null)
    {
        var context = new TenantContext();
        var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();

        var authOptions = Microsoft.Extensions.Options.Options.Create(new AuthOptions());
        var webAuthnOptions = Microsoft.Extensions.Options.Options.Create(webAuthn);
        var ceremony = new WebAuthnCeremony(CreateFido2(webAuthn), webAuthnOptions);
        return new AuthService(
            db,
            authOptions,
            webAuthnOptions,
            clock ?? postgres.Clock,
            new PasswordService(),
            new OpaqueTokenService(),
            new JwtAccessTokenService(authOptions),
            new PasswordPolicy(authOptions),
            new NoEmailProvider(),
            new AuditWriter(db, clock ?? postgres.Clock),
            new AllowedSubscriptionService(),
            context,
            ceremony,
            NullLogger<AuthService>.Instance);
    }

    private static Fido2NetLib.IFido2 CreateFido2(WebAuthnOptions options) =>
        new Fido2NetLib.Fido2(new Fido2NetLib.Fido2Configuration
        {
            ServerDomain = options.ServerDomain,
            ServerName = options.ServerName,
            Origins = options.Origins.ToHashSet(),
            TimestampDriftTolerance = 300_000
        });

    private async Task<(Guid UserId, string Email, string Password)> SeedPlatformOperatorAsync()
    {
        var userId = Guid.NewGuid();
        var password = "Platform-Password-123";
        var email = $"platform-{userId:N}@educore.test";
        var hash = new PasswordService().Hash(password);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,@hash,'Platform Operator','Active',true,0,now(),now());
            INSERT INTO identity.platform_operators
                (id,user_id,status,created_at,updated_at)
            VALUES (@op,@id,'Active',now(),now());
            """, new { id = userId, email, hash, op = Guid.NewGuid() });
        return (userId, email, password);
    }

    private async Task<(Guid UserId, string Email, string Password)> SeedOwnerAsync()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var password = "Owner-Password-123";
        var email = $"owner-{userId:N}@educore.test";
        var hash = new PasswordService().Hash(password);
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,
                 academic_year_start_day,created_at,updated_at)
            VALUES (@tenant,'Owner Tenant',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,now(),now());
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,@hash,'Owner','Active',true,0,now(),now());
            INSERT INTO tenancy.memberships
                (id,tenant_id,user_id,role,status,permissions_version,permissions,created_at,updated_at)
            VALUES (@membership,@tenant,@id,'Owner','Active',1,'[]',now(),now());
            """, new
        {
            tenant = tenantId,
            slug = $"t{tenantId:N}"[..12],
            id = userId,
            email,
            hash,
            membership = Guid.NewGuid()
        });
        return (userId, email, password);
    }

    private static string Base64Url(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed class ManualClock(DateTimeOffset start) : IClock
    {
        private DateTimeOffset _now = start;
        public DateTimeOffset UtcNow => _now;
        public DateOnly TodayUtc => DateOnly.FromDateTime(_now.UtcDateTime);
        public void Advance(TimeSpan amount) => _now = _now.Add(amount);
    }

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
        public Task EnsureStaffCapacityAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStudentCapacityAsync(int additionalStudents, CancellationToken cancellationToken) =>
            Task.CompletedTask;
        public Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlanResponse>>([]);
        public Task<SubscriptionResponse?> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult<SubscriptionResponse?>(null);
        public Task<SubscriptionResponse> ChangeForTenantAsync(Guid tenantId, ChangeSubscriptionRequest request,
            Guid actorUserId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task<SubscriptionResponse> EvaluateCurrentTenantAsync(CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }
}
