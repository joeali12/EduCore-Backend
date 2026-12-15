using System.Text.Json;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Common;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Common;
using EduCore.Contracts.Learning;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class OwnerActAsTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Owner_act_as_teacher_scopes_groups_like_that_teacher()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var teacherA = Guid.NewGuid();
        var teacherB = Guid.NewGuid();
        var groupA = Guid.NewGuid();
        var groupB = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@tenant,'ActAs Center',@slug,'EducationCenter','Active','Africa/Cairo',9,1,@now,@now);
            INSERT INTO identity.users
                (id,email,normalized_email,full_name,password_hash,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@owner,@emailO,@emailO,'Owner','test-hash','Active',true,0,@now,@now),
                   (@teacherA,@emailA,@emailA,'Arabic Teacher','test-hash','Active',true,0,@now,@now),
                   (@teacherB,@emailB,@emailB,'Chem Teacher','test-hash','Active',true,0,@now,@now);
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
            VALUES (@mOwner,@owner,'Owner','Active',1,'[]'::jsonb,@now,@tenant,@now,@now),
                   (@mA,@teacherA,'Teacher','Active',1,CAST(@teacherPerms AS jsonb),@now,@tenant,@now,@now),
                   (@mB,@teacherB,'Teacher','Active',1,CAST(@teacherPerms AS jsonb),@now,@tenant,@now,@now);
            INSERT INTO academic.groups
                (id,name,subject,monthly_fee,status,academic_year,teacher_id,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@groupA,'Arabic','Arabic',0,'Active','2026-2027',@teacherA,@owner,@tenant,@now,@now),
                   (@groupB,'Chem','Chemistry',0,'Active','2026-2027',@teacherB,@owner,@tenant,@now,@now);
            """, new
        {
            tenant = tenantId,
            slug = $"aa{tenantId:N}"[..12],
            owner = ownerId,
            teacherA,
            teacherB,
            groupA,
            groupB,
            mOwner = Guid.NewGuid(),
            mA = Guid.NewGuid(),
            mB = Guid.NewGuid(),
            emailO = $"owner-{ownerId:N}@educore.test",
            emailA = $"ar-{teacherA:N}@educore.test",
            emailB = $"ch-{teacherB:N}@educore.test",
            teacherPerms = JsonSerializer.Serialize(PermissionCatalog.ForRole(MembershipRole.Teacher)),
            now
        });

        var context = new TenantContext();
        context.SetUser(ownerId, false);
        context.SetTenant(tenantId, 1, PermissionCatalog.ForRole(MembershipRole.Owner));
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)", tenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)", ownerId.ToString());

        var audit = new AuditWriter(db, postgres.Clock);
        var actAs = new OwnerActAsService(db, context, audit);
        var session = new SessionResponse(
            ownerId, "owner@test", "Owner", tenantId, "ActAs Center", "Owner",
            PermissionCatalog.ForRole(MembershipRole.Owner).ToArray(), [], false);

        var acting = await actAs.ApplyAsync(session, teacherA, CancellationToken.None);
        Assert.Equal(teacherA, acting.ActingAsUserId);
        Assert.Equal(ownerId, acting.RealUserId);
        Assert.Equal(teacherA, context.UserId);
        Assert.Equal(ownerId, context.RealUserId);
        Assert.DoesNotContain(PermissionNames.FinanceWrite, context.Permissions);

        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)", teacherA.ToString());
        var groups = new GroupService(db, context, audit, new EfUnitOfWork(db));
        var listed = await groups.ListAsync(null, 50, CancellationToken.None);
        Assert.Equal(groupA, Assert.Single(listed.Items).Id);

        var ai = new AiService(db, context, audit, new OutboxWriter(db, postgres.Clock),
            new BackgroundJobQueue(db, postgres.Clock), new EfUnitOfWork(db),
            new AiQuotaService(db, new SubscriptionService(db, context, audit, postgres.Clock), context, postgres.Clock),
            new StubAiProvider(), postgres.Clock);
        var aiDenied = await Assert.ThrowsAsync<DomainException>(() =>
            ai.AskAsync(new AskAiRequest("Hello", null, null, null), CancellationToken.None));
        Assert.Equal("AI_CHAT_FORBIDDEN", aiDenied.Code);
        var aiStatus = await ai.GetStatusAsync(CancellationToken.None);
        Assert.Equal("Volt IQ", aiStatus.Model);

        // Pure teacher session (no owner RealUserId) cannot act as another teacher.
        context.Clear();
        context.SetUser(teacherA, false);
        context.SetTenant(tenantId, 1, PermissionCatalog.ForRole(MembershipRole.Teacher));
        var teacherSession = new SessionResponse(
            teacherA, "ar@test", "Arabic Teacher", tenantId, "ActAs Center", "Teacher",
            PermissionCatalog.ForRole(MembershipRole.Teacher).ToArray(), [], false);
        var denied = await Assert.ThrowsAsync<DomainException>(() =>
            actAs.ApplyAsync(teacherSession, teacherB, CancellationToken.None));
        Assert.Equal("OWNER_REQUIRED", denied.Code);
    }

    private sealed class StubAiProvider : IAiProvider
    {
        public string Name => "stub";
        public bool IsConfigured => true;
        public Task<AiExamResult> GenerateExamAsync(AiExamRequest request, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<AiAskResult> AskAsync(AiAskRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(new AiAskResult("ok", "stub"));
    }
}
