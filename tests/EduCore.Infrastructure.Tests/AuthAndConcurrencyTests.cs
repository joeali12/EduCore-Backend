using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Subscriptions;
using EduCore.Domain.Common;
using EduCore.Domain.Finance;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class AuthAndConcurrencyTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public void Row_versions_are_mapped_to_the_postgres_xmin_system_column()
    {
        var context = new TenantContext();
        using var db = postgres.CreateAppContext(context);

        var payment = db.Model.FindEntityType(typeof(Payment))
            ?? throw new InvalidOperationException("The Payment entity is not mapped.");
        var xmin = payment.FindProperty("xmin")
            ?? throw new InvalidOperationException("The xmin concurrency property is not mapped.");

        Assert.Equal("xmin", xmin.GetColumnName());
        Assert.True(xmin.IsConcurrencyToken);
        Assert.Null(payment.FindProperty("row_version"));
    }

    [Fact]
    public async Task Concurrent_updates_to_the_same_payment_are_rejected()
    {
        var fixture = await postgres.SeedPaymentAsync(10m, 10m);
        await using var firstDb = await OpenTenantContextAsync(fixture.TenantId);
        await using var secondDb = await OpenTenantContextAsync(fixture.TenantId);

        var first = await firstDb.Payments.SingleAsync(x => x.Id == fixture.PaymentId);
        var second = await secondDb.Payments.SingleAsync(x => x.Id == fixture.PaymentId);

        first.Notes = "first writer";
        await firstDb.SaveChangesAsync();

        second.Notes = "stale writer";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync());
    }

    [Fact]
    public async Task Accepting_an_invitation_succeeds_and_persists_the_audit_trail()
    {
        var tenantId = Guid.NewGuid();
        var invitationId = Guid.NewGuid();
        const string email = "invited.secretary@example.test";
        const string token = "invitation-token-for-integration-test";
        var tokenHash = new OpaqueTokenService().HashToken(token);

        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.invitations
                (id,email,normalized_email,token_hash,role,permissions,status,expires_at,
                 invited_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,@email,@normalized,@hash,'Secretary',CAST(@permissions AS jsonb),'Pending',
                    now() + interval '7 days',@inviter,@tenant,now(),now())
            """, new
        {
            id = invitationId,
            email,
            normalized = email,
            hash = tokenHash,
            permissions = "[\"students.read\"]",
            inviter = Guid.NewGuid(),
            tenant = tenantId
        });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context);

        await service.AcceptInvitationAsync(token, "Invited Secretary", "A-long-enough-password-1", CancellationToken.None);

        Assert.Equal("Secretary", await postgres.ReadAsync<string>("""
            SELECT role FROM tenancy.memberships
            WHERE tenant_id=@tenant AND user_id=(SELECT id FROM identity.users WHERE normalized_email=@email)
            """, new { tenant = tenantId, email }));
        Assert.Equal("Active", await postgres.ReadAsync<string>("""
            SELECT status FROM tenancy.memberships
            WHERE tenant_id=@tenant AND user_id=(SELECT id FROM identity.users WHERE normalized_email=@email)
            """, new { tenant = tenantId, email }));
        Assert.Equal(1, await postgres.ReadAsync<int>("""
            SELECT permissions_version FROM tenancy.memberships
            WHERE tenant_id=@tenant AND user_id=(SELECT id FROM identity.users WHERE normalized_email=@email)
            """, new { tenant = tenantId, email }));

        Assert.Equal("Accepted", await postgres.ReadAsync<string>(
            "SELECT status FROM tenancy.invitations WHERE id=@id", new { id = invitationId }));
        Assert.Equal(1, await postgres.ReadAsync<int>("""
            SELECT count(*) FROM platform.audit_logs
            WHERE tenant_id=@tenant AND action='auth.invitation.accepted'
            """, new { tenant = tenantId }));
    }

    [Fact]
    public async Task Login_and_logout_audit_entries_are_persisted()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const string email = "owner@example.test";
        const string password = "A-long-enough-password-1";
        var passwordHash = new PasswordService().Hash(password);

        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@normalized,@hash,'Test Owner','Active',true,0,now(),now())
            """, new { id = userId, email, normalized = email, hash = passwordHash });
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@id,@user,'Owner','Active',1,'[]'::jsonb,now(),@tenant,now(),now())
            """, new { id = Guid.NewGuid(), user = userId, tenant = tenantId });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context);

        var login = (await service.LoginAsync(new LoginRequest(email, password), "127.0.0.1", "integration-test",
            CancellationToken.None)).Session!;

        Assert.Equal(tenantId, login.Session.ActiveTenantId);
        Assert.Equal("Integration Tenant", login.Session.ActiveTenantName);
        Assert.Equal(1, await postgres.ReadAsync<int>("""
            SELECT count(*) FROM platform.audit_logs
            WHERE tenant_id=@tenant AND actor_user_id=@user AND action='auth.login.succeeded'
            """, new { tenant = tenantId, user = userId }));

        // Mimic SessionMiddleware: keep one connection open and set the
        // session-level RLS context before the authenticated request runs.
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            tenantId.ToString());
        await service.LogoutAsync(login.SessionToken, CancellationToken.None);

        Assert.Equal(1, await postgres.ReadAsync<int>("""
            SELECT count(*) FROM platform.audit_logs
            WHERE tenant_id=@tenant AND actor_user_id=@user AND action='auth.logout'
            """, new { tenant = tenantId, user = userId }));
    }

    [Fact]
    public async Task Concurrent_invitations_for_the_same_email_create_one_pending_record()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        const string email = "duplicate.invitee@example.test";
        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,'not-used','Owner','Active',true,0,now(),now())
            """, new { id = ownerId, email = $"owner-{ownerId:N}@example.test" });
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@id,@user,'Owner','Active',1,'[]'::jsonb,now(),@tenant,now(),now())
            """, new { id = Guid.NewGuid(), user = ownerId, tenant = tenantId });

        var first = await OpenTenantAsync(tenantId, ownerId);
        await using var firstDb = first.Db;
        var second = await OpenTenantAsync(tenantId, ownerId);
        await using var secondDb = second.Db;
        var emailProvider = new CountingEmailProvider();
        var firstService = CreateAuthService(firstDb, first.Context, emailProvider);
        var secondService = CreateAuthService(secondDb, second.Context, emailProvider);
        var request = new CreateInvitationRequest(email, "Duplicate Invitee", "Secretary", null);

        async Task<object> Attempt(AuthService service)
        {
            try
            {
                return await service.CreateInvitationAsync(tenantId, request, ownerId, false, CancellationToken.None);
            }
            catch (DomainException exception)
            {
                return exception;
            }
        }

        var outcomes = await Task.WhenAll(Attempt(firstService), Attempt(secondService));

        Assert.Single(outcomes.OfType<InvitationResponse>());
        var rejected = Assert.Single(outcomes.OfType<DomainException>());
        Assert.Equal("INVITATION_EXISTS", rejected.Code);
        Assert.Equal(1, emailProvider.SentCount);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.invitations WHERE tenant_id=@tenant AND normalized_email=@email AND status='Pending'",
            new { tenant = tenantId, email }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='auth.invitation.created'",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Expired_pending_invitation_does_not_block_reinviting_the_same_email()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        const string email = "expired.invitee@example.test";
        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@owner,@ownerEmail,@ownerEmail,'not-used','Owner','Active',true,0,now(),now());
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@membership,@owner,'Owner','Active',1,'[]'::jsonb,now(),@tenant,now(),now());
            INSERT INTO tenancy.invitations
                (id,email,normalized_email,token_hash,role,permissions,status,expires_at,
                 invited_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@invitation,@email,@email,'expired-token-hash','Secretary','[]'::jsonb,'Pending',
                    now()-interval '1 day',@owner,@tenant,now()-interval '8 days',now()-interval '8 days');
            """, new
        {
            owner = ownerId,
            ownerEmail = $"owner-{ownerId:N}@example.test",
            membership = Guid.NewGuid(),
            invitation = Guid.NewGuid(),
            email,
            tenant = tenantId
        });

        var opened = await OpenTenantAsync(tenantId, ownerId);
        await using var db = opened.Db;
        var service = CreateAuthService(db, opened.Context);
        var created = await service.CreateInvitationAsync(tenantId,
            new CreateInvitationRequest(email, "Expired Invitee", "Secretary", null),
            ownerId, false, CancellationToken.None);

        Assert.Equal(email, created.Email);
        Assert.Equal("Expired", await postgres.ReadAsync<string>(
            "SELECT status FROM tenancy.invitations WHERE tenant_id=@tenant AND token_hash='expired-token-hash'",
            new { tenant = tenantId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.invitations WHERE tenant_id=@tenant AND normalized_email=@email AND status='Pending'",
            new { tenant = tenantId, email }));
        Assert.Equal(2L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.invitations WHERE tenant_id=@tenant AND normalized_email=@email",
            new { tenant = tenantId, email }));
    }

    [Fact]
    public async Task Accepting_an_invitation_cannot_reactivate_a_disabled_user()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var disabledUserId = Guid.NewGuid();
        const string email = "disabled.invitee@example.test";
        var rawToken = "disabled-account-invitation-token";
        var tokenHash = new OpaqueTokenService().HashToken(rawToken);
        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@owner,@ownerEmail,@ownerEmail,'not-used','Owner','Active',true,0,now(),now()),
                   (@disabled,@email,@email,'not-used','Disabled Invitee','Disabled',true,0,now(),now());
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@membership,@owner,'Owner','Active',1,'[]'::jsonb,now(),@tenant,now(),now());
            INSERT INTO tenancy.invitations
                (id,email,normalized_email,token_hash,role,permissions,status,expires_at,
                 invited_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@invitation,@email,@email,@hash,'Secretary','[]'::jsonb,'Pending',
                    now()+interval '1 day',@owner,@tenant,now(),now());
            """, new
        {
            owner = ownerId,
            ownerEmail = $"owner-{ownerId:N}@example.test",
            disabled = disabledUserId,
            membership = Guid.NewGuid(),
            invitation = Guid.NewGuid(),
            email,
            hash = tokenHash,
            tenant = tenantId
        });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context);
        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.AcceptInvitationAsync(rawToken, "Disabled Invitee", "A-long-enough-password-1",
                CancellationToken.None));

        Assert.Equal("ACCOUNT_DISABLED", rejected.Code);
        Assert.Equal("Disabled", await postgres.ReadAsync<string>(
            "SELECT status FROM identity.users WHERE id=@id", new { id = disabledUserId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.memberships WHERE tenant_id=@tenant AND user_id=@user",
            new { tenant = tenantId, user = disabledUserId }));
    }

    [Fact]
    public async Task Password_reset_cannot_reactivate_a_disabled_user()
    {
        var disabledUserId = Guid.NewGuid();
        const string email = "disabled.reset@example.test";
        var rawToken = "disabled-account-reset-token";
        var tokenHash = new OpaqueTokenService().HashToken(rawToken);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,'not-used','Disabled Reset','Disabled',true,0,now(),now());
            INSERT INTO identity.password_reset_tokens
                (id,user_id,token_hash,expires_at,created_at,updated_at)
            VALUES (@token,@id,@hash,now()+interval '30 minutes',now(),now());
            """, new { id = disabledUserId, email, token = Guid.NewGuid(), hash = tokenHash });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context);
        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.ResetPasswordAsync(rawToken, "A-new-long-password-1", CancellationToken.None));

        Assert.Equal("ACCOUNT_DISABLED", rejected.Code);
        Assert.Equal("Disabled", await postgres.ReadAsync<string>(
            "SELECT status FROM identity.users WHERE id=@id", new { id = disabledUserId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM identity.password_reset_tokens WHERE user_id=@id AND used_at IS NOT NULL",
            new { id = disabledUserId }));
    }

    [Fact]
    public async Task Concurrent_failed_logins_cannot_lose_lockout_increments()
    {
        var userId = Guid.NewGuid();
        const string email = "lockout.race@example.test";
        const string password = "A-long-enough-password-1";
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,@hash,'Lockout Race','Active',true,0,now(),now())
            """, new { id = userId, email, hash = new PasswordService().Hash(password) });

        var attempts = Enumerable.Range(0, 5).Select(async _ =>
        {
            var context = new TenantContext();
            await using var db = postgres.CreateAppContext(context);
            var service = CreateAuthService(db, context);
            try
            {
                await service.LoginAsync(new LoginRequest(email, "Wrong-password-123"), null, null,
                    CancellationToken.None);
            }
            catch (DomainException)
            {
                // Expected: every attempt fails and contributes to the lockout.
            }
        });
        await Task.WhenAll(attempts);

        Assert.True(await postgres.ReadAsync<bool>(
            "SELECT lockout_ends_at IS NOT NULL FROM identity.users WHERE id=@id", new { id = userId }));
        Assert.Equal(0, await postgres.ReadAsync<int>(
            "SELECT failed_login_count FROM identity.users WHERE id=@id", new { id = userId }));
    }

    [Fact]
    public async Task Reactivating_a_suspended_membership_cannot_exceed_the_staff_limit()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var suspendedMembershipId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await SeedPlanAsync(tenantId, maxStaff: 2);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@owner,@ownerEmail,@ownerEmail,'not-used','Owner','Active',true,0,now(),now()),
                   (@member,@memberEmail,@memberEmail,'not-used','Suspended Member','Active',true,0,now(),now()),
                   (@replacement,@replacementEmail,@replacementEmail,'not-used','Replacement','Active',true,0,now(),now());
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@ownerMembership,@owner,'Owner','Active',1,'[]'::jsonb,now(),@tenant,now(),now()),
                   (@suspended,@member,'Secretary','Suspended',1,'[]'::jsonb,now(),@tenant,now(),now()),
                   (@replacementMembership,@replacement,'Secretary','Active',1,'[]'::jsonb,now(),@tenant,now(),now());
            """, new
        {
            owner = ownerId,
            ownerEmail = $"owner-{ownerId:N}@example.test",
            member = Guid.NewGuid(),
            memberEmail = $"member-{tenantId:N}@example.test",
            replacement = Guid.NewGuid(),
            replacementEmail = $"replacement-{tenantId:N}@example.test",
            ownerMembership = Guid.NewGuid(),
            suspended = suspendedMembershipId,
            replacementMembership = Guid.NewGuid(),
            tenant = tenantId
        });

        var opened = await OpenTenantAsync(tenantId, ownerId);
        await using var db = opened.Db;
        var subscription = new SubscriptionService(db, opened.Context,
            new AuditWriter(db, postgres.Clock), postgres.Clock);
        var service = CreateAuthService(db, opened.Context, subscription: subscription);

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.UpdateMembershipAsync(tenantId, suspendedMembershipId,
                new UpdateMembershipRequest(null, null, "Active"), ownerId, CancellationToken.None));

        Assert.Equal("PLAN_STAFF_LIMIT_REACHED", rejected.Code);
        Assert.Equal("Suspended", await postgres.ReadAsync<string>(
            "SELECT status FROM tenancy.memberships WHERE id=@id", new { id = suspendedMembershipId }));
        Assert.Equal(2L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.memberships WHERE tenant_id=@tenant AND status IN ('Active','Invited')",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Concurrent_invitations_cannot_exceed_the_plan_staff_limit()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,'not-used','Owner','Active',true,0,now(),now())
            """, new { id = ownerId, email = $"owner-{ownerId:N}@example.test" });
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@id,@user,'Owner','Active',1,'[]'::jsonb,now(),@tenant,now(),now())
            """, new { id = Guid.NewGuid(), user = ownerId, tenant = tenantId });
        await SeedPlanAsync(tenantId, maxStaff: 2);

        var first = await OpenTenantAsync(tenantId, ownerId);
        await using var firstDb = first.Db;
        var second = await OpenTenantAsync(tenantId, ownerId);
        await using var secondDb = second.Db;
        var emailProvider = new CountingEmailProvider();
        var firstService = CreateAuthService(firstDb, first.Context, emailProvider,
            subscription: new SubscriptionService(firstDb, first.Context,
                new AuditWriter(firstDb, postgres.Clock), postgres.Clock));
        var secondService = CreateAuthService(secondDb, second.Context, emailProvider,
            subscription: new SubscriptionService(secondDb, second.Context,
                new AuditWriter(secondDb, postgres.Clock), postgres.Clock));

        async Task<object> Attempt(AuthService service, string invitee)
        {
            try
            {
                return await service.CreateInvitationAsync(tenantId,
                    new CreateInvitationRequest(invitee, "Invited Person", "Secretary", null),
                    ownerId, false, CancellationToken.None);
            }
            catch (DomainException exception)
            {
                return exception;
            }
        }

        var outcomes = await Task.WhenAll(
            Attempt(firstService, "staff-one@example.test"),
            Attempt(secondService, "staff-two@example.test"));

        Assert.Single(outcomes.OfType<InvitationResponse>());
        var rejected = Assert.Single(outcomes.OfType<DomainException>());
        Assert.Equal("PLAN_STAFF_LIMIT_REACHED", rejected.Code);
        Assert.Equal(1, emailProvider.SentCount);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM tenancy.invitations WHERE tenant_id=@tenant AND status='Pending'",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Session_touch_is_throttled_and_cannot_extend_a_revoked_session()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const string email = "session-owner@example.test";
        const string password = "A-long-enough-password-1";
        var passwordHash = new PasswordService().Hash(password);

        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,@hash,'Session Owner','Active',true,0,now(),now())
            """, new { id = userId, email, normalized = email, hash = passwordHash });
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@id,@user,'Owner','Active',1,'[]'::jsonb,now(),@tenant,now(),now())
            """, new { id = Guid.NewGuid(), user = userId, tenant = tenantId });

        var start = new DateTimeOffset(2026, 10, 31, 12, 0, 0, TimeSpan.Zero);
        var clock = new ManualClock(start);
        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context, clock: clock);
        var login = (await service.LoginAsync(new LoginRequest(email, password), "127.0.0.1", "test",
            CancellationToken.None)).Session!;
        // SessionMiddleware establishes the tenant on the open connection
        // before authenticated requests, including logout, run.
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            tenantId.ToString());

        var initialLastSeen = await ReadEpochAsync("last_seen_at", login.SessionToken);
        var initialIdleExpiry = await ReadEpochAsync("idle_expires_at", login.SessionToken);

        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.NotNull(await service.ResolveSessionAsync(login.SessionToken, CancellationToken.None));
        Assert.Equal(initialLastSeen, await ReadEpochAsync("last_seen_at", login.SessionToken), 3);
        Assert.Equal(initialIdleExpiry, await ReadEpochAsync("idle_expires_at", login.SessionToken), 3);

        clock.Advance(TimeSpan.FromSeconds(51));
        Assert.NotNull(await service.ResolveSessionAsync(login.SessionToken, CancellationToken.None));
        Assert.Equal(clock.UtcNow.ToUnixTimeMilliseconds() / 1000d,
            await ReadEpochAsync("last_seen_at", login.SessionToken), 3);
        Assert.Equal(clock.UtcNow.AddMinutes(60).ToUnixTimeMilliseconds() / 1000d,
            await ReadEpochAsync("idle_expires_at", login.SessionToken), 3);

        var touchedLastSeen = await ReadEpochAsync("last_seen_at", login.SessionToken);
        await service.LogoutAsync(login.SessionToken, CancellationToken.None);
        Assert.Null(await service.ResolveSessionAsync(login.SessionToken, CancellationToken.None));
        Assert.Equal(touchedLastSeen, await ReadEpochAsync("last_seen_at", login.SessionToken), 3);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM identity.sessions WHERE user_id=@user AND revoked_at IS NOT NULL",
            new { user = userId }));
    }

    [Fact]
    public void Account_rate_limiter_is_case_insensitive_and_resets_after_the_window()
    {
        var clock = new ManualClock(new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero));
        var limiter = new AccountRateLimiter(clock);
        var key = AccountRateLimiter.KeyForEmail("  User@Example.Test ");
        Assert.Equal(key, AccountRateLimiter.KeyForEmail("user@example.test"));

        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.True(limiter.TryAcquire(key, 3, TimeSpan.FromMinutes(1)));
        }

        Assert.False(limiter.TryAcquire(key, 3, TimeSpan.FromMinutes(1)));
        clock.Advance(TimeSpan.FromSeconds(61));
        Assert.True(limiter.TryAcquire(key, 3, TimeSpan.FromMinutes(1)));
        Assert.NotEqual(key, AccountRateLimiter.KeyForToken("user@example.test"));
    }

    [Fact]
    public async Task Locked_out_login_uses_the_same_generic_error_as_invalid_credentials()
    {
        var userId = Guid.NewGuid();
        const string email = "locked.response@example.test";
        const string password = "A-long-enough-password-1";
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,lockout_ends_at,created_at,updated_at)
            VALUES (@id,@email,@email,@hash,'Locked User','Active',true,0,
                    now() + interval '10 minutes',now(),now())
            """, new { id = userId, email, hash = new PasswordService().Hash(password) });
        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context);

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.LoginAsync(new LoginRequest(email, password), null, null, CancellationToken.None));

        Assert.Equal("INVALID_CREDENTIALS", rejected.Code);
        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM platform.audit_logs
            WHERE actor_user_id=@id AND action='auth.login.failed' AND new_values_json->>'reason'='locked_out'
            """, new { id = userId }));
    }

    [Fact]
    public async Task Switching_tenant_rotates_the_token_without_extending_the_absolute_session_expiry()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const string email = "switch-owner@example.test";
        const string password = "A-long-enough-password-1";
        await SeedTenantAsync(tenantA);
        await SeedTenantAsync(tenantB);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,@email,@email,@hash,'Switch Owner','Active',true,0,now(),now());
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@a,@user,'Owner','Active',1,'[]'::jsonb,now(),@tenantA,now(),now()),
                   (@b,@user,'Secretary','Active',1,'[]'::jsonb,now(),@tenantB,now(),now());
            """, new
        {
            id = userId,
            email,
            hash = new PasswordService().Hash(password),
            user = userId,
            a = Guid.NewGuid(),
            b = Guid.NewGuid(),
            tenantA,
            tenantB
        });
        var start = new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.Zero);
        var clock = new ManualClock(start);
        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var service = CreateAuthService(db, context, clock: clock);

        var login = (await service.LoginAsync(new LoginRequest(email, password, tenantA), null, null,
            CancellationToken.None)).Session!;
        clock.Advance(TimeSpan.FromMinutes(10));
        var switched = await service.SwitchTenantAsync(login.SessionToken, tenantB, CancellationToken.None);

        Assert.Equal(tenantB, switched.Session.ActiveTenantId);
        Assert.Equal(login.ExpiresAt, switched.ExpiresAt);
        Assert.NotEqual(login.SessionToken, switched.SessionToken);
        Assert.Equal(login.ExpiresAt.ToUnixTimeMilliseconds() / 1000d,
            await ReadEpochAsync("expires_at", switched.SessionToken), 3);
        Assert.Equal(clock.UtcNow.AddMinutes(60).ToUnixTimeMilliseconds() / 1000d,
            await ReadEpochAsync("idle_expires_at", switched.SessionToken), 3);
    }

    private async Task<double> ReadEpochAsync(string column, string sessionToken) =>
        await postgres.ReadAsync<double>(
            $"SELECT extract(epoch FROM {column})::double precision FROM identity.sessions WHERE token_hash=@hash",
            new { hash = new OpaqueTokenService().HashToken(sessionToken) });

    private async Task<(EduCoreDbContext Db, TenantContext Context)> OpenTenantAsync(Guid tenantId, Guid userId)
    {
        var context = new TenantContext();
        context.SetUser(userId, false);
        context.SetTenant(tenantId, 0, []);
        var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            tenantId.ToString());
        return (db, context);
    }

    private async Task<EduCoreDbContext> OpenTenantContextAsync(Guid tenantId)
    {
        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(tenantId, 0, []);
        var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            tenantId.ToString());
        return db;
    }

    private async Task SeedTenantAsync(Guid tenantId) =>
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,
                 academic_year_start_day,created_at,updated_at)
            VALUES (@id,'Integration Tenant',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,now(),now())
            """, new { id = tenantId, slug = $"t{tenantId:N}"[..12] });

    private AuthService CreateAuthService(
        EduCoreDbContext db,
        TenantContext context,
        IEmailProvider? email = null,
        IClock? clock = null,
        ISubscriptionService? subscription = null,
        WebAuthnOptions? webAuthn = null)
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AuthOptions());
        var webAuthnOptions = Microsoft.Extensions.Options.Options.Create(webAuthn ?? new WebAuthnOptions
        {
            BypassForDevelopment = true
        });
        return new AuthService(db, options, webAuthnOptions, clock ?? postgres.Clock, new PasswordService(), new OpaqueTokenService(),
            new JwtAccessTokenService(options),
            new PasswordPolicy(options), email ?? new RecordingEmailProvider(), new AuditWriter(db, postgres.Clock),
            subscription ?? new AllowedSubscriptionService(), context, CreateWebAuthnCeremony(webAuthnOptions),
            NullLogger<AuthService>.Instance);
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

    private async Task SeedPlanAsync(Guid tenantId, int maxStaff)
    {
        var planId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO subscriptions.plans
                (id,code,name,monthly_price,currency,ai_monthly_quota,max_students,max_staff,
                 is_active,created_at,updated_at)
            VALUES (@id,@code,'Staff Test Plan',0,'EGP',0,100,@staff,true,now(),now());
            INSERT INTO subscriptions.tenant_subscriptions
                (id,plan_id,status,current_period_start,current_period_end,next_billing_date,
                 tenant_id,created_at,updated_at)
            VALUES (@subscription,@plan,'Active',CURRENT_DATE,CURRENT_DATE + 30,CURRENT_DATE + 30,
                    @tenant,now(),now());
            """, new
        {
            id = planId,
            code = $"staff-{planId:N}"[..24],
            staff = maxStaff,
            subscription = Guid.NewGuid(),
            plan = planId,
            tenant = tenantId
        });
    }

    private sealed class RecordingEmailProvider : IEmailProvider
    {
        public string Name => "test";
        public bool IsConfigured => true;
        public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody,
            CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderSendResult(true, true, Guid.NewGuid().ToString("N"), null));
    }

    private sealed class CountingEmailProvider : IEmailProvider
    {
        private int _sentCount;

        public string Name => "test";
        public bool IsConfigured => true;
        public int SentCount => Volatile.Read(ref _sentCount);

        public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _sentCount);
            return Task.FromResult(new ProviderSendResult(true, true, Guid.NewGuid().ToString("N"), null));
        }
    }

    private sealed class ManualClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; private set; } = now;
        public DateOnly TodayUtc => DateOnly.FromDateTime(UtcNow.UtcDateTime);
        public void Advance(TimeSpan delta) => UtcNow += delta;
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
