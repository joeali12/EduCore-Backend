using Dapper;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Academic;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Common;
using EduCore.Contracts.Subscriptions;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;
using FileOptions = EduCore.Infrastructure.Options.FileOptions;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class StudentPortalSchemaAndRlsTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Student_portal_columns_and_submission_table_match_the_model()
    {
        Assert.Equal(80, await postgres.ReadAsync<int>("""
            SELECT character_maximum_length
            FROM information_schema.columns
            WHERE table_schema = 'academic' AND table_name = 'students' AND column_name = 'student_code'
            """));

        var studentColumns = await postgres.QueryAsync<string>("""
            SELECT column_name FROM information_schema.columns
            WHERE table_schema = 'academic' AND table_name = 'students'
              AND column_name IN ('user_id','phone','qr_payload','activation_token_hash','activation_expires_at')
            ORDER BY 1
            """);
        Assert.Equal(
            ["activation_expires_at", "activation_token_hash", "phone", "qr_payload", "user_id"],
            studentColumns.ToArray());

        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema = 'platform' AND table_name = 'file_objects' AND column_name = 'extracted_text'
            """));

        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM pg_indexes
            WHERE schemaname = 'academic'
              AND indexname = 'i_x_assignment_submissions_tenant_id_assignment_id_student_id'
            """));

        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM pg_constraint
            WHERE conname = 'a_k_group_assignments_tenant_id_id'
            """));
    }

    [Fact]
    public async Task Assignment_submissions_have_forced_rls_and_block_cross_tenant_write()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var studentA = Guid.NewGuid();
        var studentB = Guid.NewGuid();
        var groupA = Guid.NewGuid();
        var groupB = Guid.NewGuid();
        var assignmentA = Guid.NewGuid();
        var assignmentB = Guid.NewGuid();
        var submissionB = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@a,'A',@sa,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now),
                   (@b,'B',@sb,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now);

            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@studentA,'STA','Student A','Active',CURRENT_DATE,@a,@now,@now),
                   (@studentB,'STB','Student B','Active',CURRENT_DATE,@b,@now,@now);

            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@groupA,'GA',0,'Active','2026-2027',@user,@a,@now,@now),
                   (@groupB,'GB',0,'Active','2026-2027',@user,@b,@now,@now);

            INSERT INTO academic.group_assignments
                (id,group_id,title,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@assignmentA,@groupA,'Homework A',@user,@a,@now,@now),
                   (@assignmentB,@groupB,'Homework B',@user,@b,@now,@now);

            INSERT INTO academic.assignment_submissions
                (id,assignment_id,student_id,notes,submitted_at,tenant_id,created_at,updated_at)
            VALUES (@submissionB,@assignmentB,@studentB,'from B',@now,@b,@now,@now);
            """, new
        {
            a = tenantA,
            b = tenantB,
            sa = $"a{tenantA:N}"[..9],
            sb = $"b{tenantB:N}"[..9],
            studentA,
            studentB,
            groupA,
            groupB,
            assignmentA,
            assignmentB,
            submissionB,
            user = Guid.NewGuid(),
            now
        });

        Assert.True(await postgres.ReadAsync<bool>("""
            SELECT c.relrowsecurity AND c.relforcerowsecurity
            FROM pg_class c
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'academic' AND c.relname = 'assignment_submissions'
            """));

        await using var connection = new NpgsqlConnection(postgres.AppConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync(
            "SELECT set_config('app.current_tenant_id', @tenant, true)",
            new { tenant = tenantA.ToString() },
            transaction);

        Assert.Equal(0L, await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM academic.assignment_submissions WHERE id = @id",
            new { id = submissionB },
            transaction));

        var update = await connection.ExecuteAsync(
            "UPDATE academic.assignment_submissions SET notes = 'stolen' WHERE id = @id",
            new { id = submissionB },
            transaction);
        Assert.Equal(0, update);

        var delete = await connection.ExecuteAsync(
            "DELETE FROM academic.assignment_submissions WHERE id = @id",
            new { id = submissionB },
            transaction);
        Assert.Equal(0, delete);

        var rejected = await Assert.ThrowsAsync<PostgresException>(() => connection.ExecuteAsync("""
            INSERT INTO academic.assignment_submissions
                (id,assignment_id,student_id,notes,submitted_at,tenant_id,created_at,updated_at)
            VALUES (@id,@assignment,@student,'cross',now(),@tenant,now(),now())
            """, new
        {
            id = Guid.NewGuid(),
            assignment = assignmentB,
            student = studentB,
            tenant = tenantB
        }, transaction));
        Assert.Equal("42501", rejected.SqlState);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task Query_filters_hide_other_tenants_assignment_submissions()
    {
        var first = await postgres.SeedPaymentAsync(10m, 10m);
        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(first.TenantId, 0, []);
        await using var scoped = postgres.CreateAppContext(context);
        await scoped.Database.OpenConnectionAsync();
        await scoped.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.current_tenant_id', {0}, false)", first.TenantId.ToString());

        Assert.Equal(0, await scoped.GroupAssignmentSubmissions.CountAsync());
        Assert.Null(await scoped.Students.Select(x => x.UserId).FirstOrDefaultAsync(x => x != null));
    }

    [Fact]
    public async Task Student_activation_and_login_work_under_forced_rls()
    {
        var tenantId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var username = "ST-RLS001-TE";
        var rawToken = "student-activation-token-rls-test";
        var tokenHash = new OpaqueTokenService().HashToken(rawToken);
        var now = DateTimeOffset.UtcNow;

        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@tenant,'RLS Student Tenant',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now);

            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,activation_token_hash,activation_expires_at,
                 tenant_id,created_at,updated_at)
            VALUES (@student,@code,'Activated Student','Active',CURRENT_DATE,@hash,@exp,@tenant,@now,@now);
            """, new
        {
            tenant = tenantId,
            slug = $"sr{tenantId:N}"[..12],
            student = studentId,
            code = username,
            hash = tokenHash,
            exp = now.AddDays(7),
            now
        });

        var authOptions = Microsoft.Extensions.Options.Options.Create(new AuthOptions
        {
            JwtEnabled = true,
            AccessSecret = "integration-test-access-secret-at-least-32-chars",
            RefreshSecret = "integration-test-refresh-secret-at-least-32-chars",
        });
        var webAuthnOptions = Microsoft.Extensions.Options.Options.Create(new WebAuthnOptions { BypassForDevelopment = true });
        var fido2 = new Fido2NetLib.Fido2(new Fido2NetLib.Fido2Configuration
        {
            ServerDomain = webAuthnOptions.Value.ServerDomain,
            ServerName = webAuthnOptions.Value.ServerName,
            Origins = webAuthnOptions.Value.Origins.ToHashSet(),
            TimestampDriftTolerance = 300_000
        });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var auth = new AuthService(
            db, authOptions, webAuthnOptions, postgres.Clock, new PasswordService(), new OpaqueTokenService(),
            new JwtAccessTokenService(authOptions), new PasswordPolicy(authOptions),
            new NoopEmailProvider(), new AuditWriter(db, postgres.Clock),
            new AllowedSubscription(), context, new WebAuthnCeremony(fido2, webAuthnOptions),
            NullLogger<AuthService>.Instance);

        var activated = await auth.ActivateStudentAsync(
            new ActivateStudentRequest(username, rawToken, "Student-Strong-Pass-1"),
            "127.0.0.1", "xunit", CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(activated.AccessToken));

        var loginContext = new TenantContext();
        await using var loginDb = postgres.CreateAppContext(loginContext);
        var loginAuth = new AuthService(
            loginDb, authOptions, webAuthnOptions, postgres.Clock, new PasswordService(), new OpaqueTokenService(),
            new JwtAccessTokenService(authOptions), new PasswordPolicy(authOptions),
            new NoopEmailProvider(), new AuditWriter(loginDb, postgres.Clock),
            new AllowedSubscription(), loginContext, new WebAuthnCeremony(fido2, webAuthnOptions),
            NullLogger<AuthService>.Instance);

        var loggedIn = await loginAuth.IssueStudentApiTokensAsync(
            new StudentTokenLoginRequest(username, "Student-Strong-Pass-1", null),
            "127.0.0.1", "xunit", CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(loggedIn.AccessToken));
        Assert.NotNull(await postgres.ReadAsync<Guid?>("SELECT user_id FROM academic.students WHERE id = @id", new { id = studentId }));
    }

    [Fact]
    public async Task Student_cannot_access_other_group_files_poison_text_read_peer_submissions_or_group_analysis()
    {
        var tenantId = Guid.NewGuid();
        var teacherUserId = Guid.NewGuid();
        var student1UserId = Guid.NewGuid();
        var student2UserId = Guid.NewGuid();
        var student1Id = Guid.NewGuid();
        var student2Id = Guid.NewGuid();
        var groupA = Guid.NewGuid();
        var groupB = Guid.NewGuid();
        var assignmentA = Guid.NewGuid();
        var teacherNoteAId = Guid.NewGuid();
        var teacherNoteBId = Guid.NewGuid();
        var student1FileId = Guid.NewGuid();
        var student2FileId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@tenant,'Scope Isolation Tenant',@slug,'EducationCenter','Active','Africa/Cairo',9,1,@now,@now);

            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@tUser,'t@test.local','t@test.local','h','Teacher','Active',true,0,@now,@now),
                   (@s1User,'s1@test.local','s1@test.local','h','Student One','Active',true,0,@now,@now),
                   (@s2User,'s2@test.local','s2@test.local','h','Student Two','Active',true,0,@now,@now);

            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
            VALUES (@mT,@tUser,'Teacher','Active',1,'[]'::jsonb,@now,@tenant,@now,@now),
                   (@m1,@s1User,'Student','Active',1,'[]'::jsonb,@now,@tenant,@now,@now),
                   (@m2,@s2User,'Student','Active',1,'[]'::jsonb,@now,@tenant,@now,@now);

            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,teacher_id,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@groupA,'Group A',300,'Active','2026-2027',@tUser,@tUser,@tenant,@now,@now),
                   (@groupB,'Group B',300,'Active','2026-2027',@tUser,@tUser,@tenant,@now,@now);

            INSERT INTO academic.students
                (id,student_code,full_name,user_id,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@s1,'ST-1','Student One',@s1User,'Active',CURRENT_DATE,@tenant,@now,@now),
                   (@s2,'ST-2','Student Two',@s2User,'Active',CURRENT_DATE,@tenant,@now,@now);

            INSERT INTO academic.enrollments
                (id,group_id,student_id,enrolled_at,status,tenant_id,created_at,updated_at)
            VALUES (@e1,@groupA,@s1,CURRENT_DATE,'Active',@tenant,@now,@now),
                   (@e2,@groupA,@s2,CURRENT_DATE,'Active',@tenant,@now,@now);

            INSERT INTO academic.group_assignments
                (id,group_id,title,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@assignmentA,@groupA,'HW 1',@tUser,@tenant,@now,@now);

            INSERT INTO platform.file_objects
                (id,bucket,object_key,file_name,content_type,size_bytes,group_id,status,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@noteA,'educore-private','k1','noteA.pdf','application/pdf',100,@groupA,'Uploaded',@tUser,@tenant,@now,@now),
                   (@noteB,'educore-private','k2','noteB.pdf','application/pdf',100,@groupB,'Uploaded',@tUser,@tenant,@now,@now),
                   (@f1,'educore-private','k3','s1hw.pdf','application/pdf',100,@groupA,'Uploaded',@s1User,@tenant,@now,@now),
                   (@f2,'educore-private','k4','s2hw.pdf','application/pdf',100,@groupA,'Uploaded',@s2User,@tenant,@now,@now);

            INSERT INTO academic.assignment_submissions
                (id,assignment_id,student_id,file_id,notes,submitted_at,tenant_id,created_at,updated_at)
            VALUES (@sub1,@assignmentA,@s1,@f1,'mine',@now,@tenant,@now,@now),
                   (@sub2,@assignmentA,@s2,@f2,'peer secret',@now,@tenant,@now,@now);
            """, new
        {
            tenant = tenantId,
            slug = $"iso{tenantId:N}"[..12],
            tUser = teacherUserId,
            s1User = student1UserId,
            s2User = student2UserId,
            mT = Guid.NewGuid(),
            m1 = Guid.NewGuid(),
            m2 = Guid.NewGuid(),
            groupA,
            groupB,
            s1 = student1Id,
            s2 = student2Id,
            e1 = Guid.NewGuid(),
            e2 = Guid.NewGuid(),
            assignmentA,
            noteA = teacherNoteAId,
            noteB = teacherNoteBId,
            f1 = student1FileId,
            f2 = student2FileId,
            sub1 = Guid.NewGuid(),
            sub2 = Guid.NewGuid(),
            now
        });

        var context = new TenantContext();
        context.SetUser(student1UserId, false);
        context.SetTenant(tenantId, 1, PermissionCatalog.ForRole(MembershipRole.Student));
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)", tenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)", student1UserId.ToString());

        var files = new FileService(
            db, context, new AuditWriter(db, postgres.Clock), new EfUnitOfWork(db),
            new DummyStorage(),
            Microsoft.Extensions.Options.Options.Create(new FileOptions()),
            Microsoft.Extensions.Options.Options.Create(new ProviderOptions { S3 = new S3Options() }),
            new AllowedSubscription(),
            postgres.Clock);

        var listed = await files.ListAsync(null, CancellationToken.None);
        Assert.Equal(2, listed.Count);
        Assert.Contains(listed, f => f.Id == teacherNoteAId);
        Assert.Contains(listed, f => f.Id == student1FileId);
        Assert.DoesNotContain(listed, f => f.Id == teacherNoteBId || f.Id == student2FileId);

        var downloadB = await Assert.ThrowsAsync<DomainException>(() => files.CreateDownloadAsync(teacherNoteBId, CancellationToken.None));
        Assert.Equal("FILE_NOT_FOUND", downloadB.Code);

        var downloadPeer = await Assert.ThrowsAsync<DomainException>(() => files.CreateDownloadAsync(student2FileId, CancellationToken.None));
        Assert.Equal("FILE_NOT_FOUND", downloadPeer.Code);

        var poison = await Assert.ThrowsAsync<DomainException>(() => files.AttachExtractedTextAsync(teacherNoteAId, "injected", CancellationToken.None));
        Assert.Equal("FILE_ACCESS_DENIED", poison.Code);

        var classroom = new GroupClassroomService(db, context, new AuditWriter(db, postgres.Clock), postgres.Clock);
        var subs = await classroom.ListSubmissionsAsync(groupA, null, CancellationToken.None);
        Assert.Single(subs);
        Assert.Equal(student1Id, subs[0].StudentId);

        var hijackFile = await Assert.ThrowsAsync<DomainException>(() =>
            classroom.SubmitAssignmentAsync(assignmentA, new SubmitGroupAssignmentRequest(student2FileId, "steal"), CancellationToken.None));
        Assert.Equal("ASSIGNMENT_FILE_NOT_FOUND", hijackFile.Code);

        var groups = new GroupService(db, context, new AuditWriter(db, postgres.Clock), new EfUnitOfWork(db));
        var analysis = await Assert.ThrowsAsync<DomainException>(() => groups.GetAnalysisAsync(groupA, CancellationToken.None));
        Assert.Equal("FORBIDDEN", analysis.Code);
    }

    [Fact]
    public async Task Student_list_returns_active_group_and_transfer_and_reissue_invite_work_under_rls()
    {
        var tenantId = Guid.NewGuid();
        var secretaryUserId = Guid.NewGuid();
        var groupAId = Guid.NewGuid();
        var groupBId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@tenant,'Transfer Tenant',@slug,'EducationCenter','Active','Africa/Cairo',9,1,@now,@now);

            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@sec,'sec@test.local','sec@test.local','h','Secretary','Active',true,0,@now,@now);

            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
            VALUES (@m,@sec,'Secretary','Active',1,'[]'::jsonb,@now,@tenant,@now,@now);

            INSERT INTO academic.groups
                (id,name,subject,monthly_fee,capacity,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@groupA,'Group Alpha','Physics',300,10,'Active','2026-2027',@sec,@tenant,@now,@now),
                   (@groupB,'Group Beta','Physics',350,10,'Active','2026-2027',@sec,@tenant,@now,@now);
            """, new
        {
            tenant = tenantId,
            slug = $"tr{tenantId:N}"[..12],
            sec = secretaryUserId,
            m = Guid.NewGuid(),
            groupA = groupAId,
            groupB = groupBId,
            now
        });

        var context = new TenantContext();
        context.SetUser(secretaryUserId, false);
        context.SetTenant(tenantId, 1, PermissionCatalog.ForRole(MembershipRole.Secretary));
        await using var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)", tenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)", secretaryUserId.ToString());

        var audit = new AuditWriter(db, postgres.Clock);
        var uow = new EfUnitOfWork(db);
        var groups = new GroupService(db, context, audit, uow);
        var students = new StudentService(db, context, audit, uow, new AllowedSubscription(), new NumberSequence(db, context),
            new DummyStorage(), postgres.Clock, new OpaqueTokenService());

        var created = await students.CreateAsync(
            new CreateStudentRequest("Transfer Student", null, "Parent", "+201012345678", null, null, null, null, groupAId, "01012345678"),
            CancellationToken.None);
        Assert.Equal(groupAId, created.GroupId);
        Assert.False(string.IsNullOrWhiteSpace(created.ActivationUrl));

        var listed = await students.ListAsync(null, 50, "01012345678", CancellationToken.None);
        var listedRow = Assert.Single(listed.Items);
        Assert.Equal(groupAId, listedRow.GroupId);
        Assert.Equal("Group Alpha", listedRow.GroupName);

        var transferred = await groups.TransferStudentAsync(
            created.Id,
            new TransferStudentRequest(groupAId, groupBId),
            CancellationToken.None);
        Assert.Equal(groupBId, transferred.GroupId);
        Assert.Equal("Group Beta", transferred.GroupName);

        var groupAStudents = await groups.ListStudentsAsync(groupAId, null, 50, CancellationToken.None);
        var groupBStudents = await groups.ListStudentsAsync(groupBId, null, 50, CancellationToken.None);
        Assert.Empty(groupAStudents.Items);
        Assert.Single(groupBStudents.Items);
        Assert.Equal(groupBId, groupBStudents.Items[0].GroupId);

        var reissued = await students.ReissueInviteAsync(created.Id, CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(reissued.ActivationUrl));
        Assert.NotEqual(created.ActivationUrl, reissued.ActivationUrl);

        await groups.UnenrollAsync(groupBId, created.Id, CancellationToken.None);
        Assert.Empty((await groups.ListStudentsAsync(groupBId, null, 50, CancellationToken.None)).Items);
    }

    [Fact]
    public async Task Exam_mcq_auto_grading_docx_export_and_student_answer_key_isolation_work_under_rls()
    {
        var tenantId = Guid.NewGuid();
        var teacherUserId = Guid.NewGuid();
        var studentUserId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@tenant,'Exam Flow Tenant',@slug,'EducationCenter','Active','Africa/Cairo',9,1,@now,@now);

            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@tUser,'et@test.local','et@test.local','h','Exam Teacher','Active',true,0,@now,@now),
                   (@sUser,'es@test.local','es@test.local','h','Exam Student','Active',true,0,@now,@now);

            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
            VALUES (@mT,@tUser,'Teacher','Active',1,'[]'::jsonb,@now,@tenant,@now,@now),
                   (@mS,@sUser,'Student','Active',1,'[]'::jsonb,@now,@tenant,@now,@now);

            INSERT INTO academic.groups
                (id,name,subject,monthly_fee,status,academic_year,teacher_id,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@groupId,'Biology A','Biology',250,'Active','2026-2027',@tUser,@tUser,@tenant,@now,@now);

            INSERT INTO academic.students
                (id,student_code,full_name,user_id,agreed_fee,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@sId,'ST-EX-1','Exam Student',@sUser,175,'Active',CURRENT_DATE,@tenant,@now,@now);

            INSERT INTO academic.enrollments
                (id,group_id,student_id,enrolled_at,status,tenant_id,created_at,updated_at)
            VALUES (@eId,@groupId,@sId,CURRENT_DATE,'Active',@tenant,@now,@now);
            """, new
        {
            tenant = tenantId,
            slug = $"ex{tenantId:N}"[..12],
            tUser = teacherUserId,
            sUser = studentUserId,
            mT = Guid.NewGuid(),
            mS = Guid.NewGuid(),
            groupId,
            sId = studentId,
            eId = Guid.NewGuid(),
            now
        });

        var teacherCtx = new TenantContext();
        teacherCtx.SetUser(teacherUserId, false);
        teacherCtx.SetTenant(tenantId, 1, PermissionCatalog.ForRole(MembershipRole.Teacher));
        await using var tDb = postgres.CreateAppContext(teacherCtx);
        await tDb.Database.OpenConnectionAsync();
        await tDb.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)", tenantId.ToString());
        await tDb.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)", teacherUserId.ToString());

        var tAudit = new AuditWriter(tDb, postgres.Clock);
        var tOutbox = new OutboxWriter(tDb, postgres.Clock);
        var tJobs = new BackgroundJobQueue(tDb, postgres.Clock);
        var tExams = new ExamService(
            tDb,
            teacherCtx,
            tAudit,
            tOutbox,
            tJobs,
            new EfUnitOfWork(tDb),
            new AiQuotaService(tDb, new AllowedSubscription(), teacherCtx, postgres.Clock),
            new OpaqueTokenService(),
            Microsoft.Extensions.Options.Options.Create(new EduCore.Infrastructure.Options.PlatformOptions { PublicApiBaseUrl = "http://localhost:8082" }),
            postgres.Clock);

        var draft = await tExams.CreateAsync(new EduCore.Contracts.Exams.CreateExamRequest(
            groupId,
            "اختبار الأحياء",
            "أجب عن كل الأسئلة",
            [
                new EduCore.Contracts.Exams.ExamQuestionRequest("أين توجد الكلوروفيل؟", 5m, "البلاستيدات الخضراء", "mcq", "easy", ["البلاستيدات الخضراء", "النواة", "الميتوكوندريا", "الجدار"]),
                new EduCore.Contracts.Exams.ExamQuestionRequest("الشمس مصدر الطاقة.", 5m, "صح", "true_false", "medium", ["صح", "خطأ"])
            ]),
            CancellationToken.None);
        Assert.Equal("Draft", draft.Status);

        var docx = await tExams.ExportDocxAsync(draft.Id, CancellationToken.None);
        Assert.True(docx.Length > 500);

        var approved = await tExams.ApproveAsync(draft.Id, CancellationToken.None);
        Assert.Equal("Approved", approved.Status);
        Assert.Equal("البلاستيدات الخضراء", approved.Questions[0].AnswerKey);

        // Student cannot see answer keys, and can submit for automatic grading.
        var studentCtx = new TenantContext();
        studentCtx.SetUser(studentUserId, false);
        studentCtx.SetTenant(tenantId, 1, PermissionCatalog.ForRole(MembershipRole.Student));
        await using var sDb = postgres.CreateAppContext(studentCtx);
        await sDb.Database.OpenConnectionAsync();
        await sDb.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)", tenantId.ToString());
        await sDb.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)", studentUserId.ToString());

        var sExams = new ExamService(
            sDb,
            studentCtx,
            new AuditWriter(sDb, postgres.Clock),
            new OutboxWriter(sDb, postgres.Clock),
            new BackgroundJobQueue(sDb, postgres.Clock),
            new EfUnitOfWork(sDb),
            new AiQuotaService(sDb, new AllowedSubscription(), studentCtx, postgres.Clock),
            new OpaqueTokenService(),
            Microsoft.Extensions.Options.Options.Create(new EduCore.Infrastructure.Options.PlatformOptions { PublicApiBaseUrl = "http://localhost:8082" }),
            postgres.Clock);

        var forStudent = await sExams.GetAsync(approved.Id, CancellationToken.None);
        Assert.All(forStudent.Questions, q => Assert.Null(q.AnswerKey));

        var submission = await sExams.SubmitAsync(approved.Id, new EduCore.Contracts.Exams.SubmitExamRequest(
            [
                new EduCore.Contracts.Exams.SubmitExamAnswerEntry(forStudent.Questions[0].Id, "البلاستيدات الخضراء"),
                new EduCore.Contracts.Exams.SubmitExamAnswerEntry(forStudent.Questions[1].Id, "صح")
            ]),
            CancellationToken.None);
        Assert.Equal("AutoGraded", submission.Status);
        Assert.Equal(10m, submission.AutoScore);
        Assert.Equal(10m, submission.FinalScore);

        var teacherSubs = await tExams.ListSubmissionsAsync(approved.Id, CancellationToken.None);
        var single = Assert.Single(teacherSubs);
        Assert.Equal(10m, single.FinalScore);
    }

    private sealed class NoopEmailProvider : IEmailProvider
    {
        public string Name => "noop";
        public bool IsConfigured => true;
        public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody, CancellationToken cancellationToken) =>
            Task.FromResult(new ProviderSendResult(true, true, "noop", null));
    }

    private sealed class DummyStorage : IObjectStorage
    {
        public string Name => "dummy";
        public bool IsConfigured => true;
        public Task<ObjectUploadTicket> CreateUploadUrlAsync(string objectKey, string contentType, TimeSpan lifetime, CancellationToken cancellationToken) =>
            Task.FromResult(new ObjectUploadTicket("https://upload.test/" + objectKey, objectKey, DateTimeOffset.UtcNow.Add(lifetime)));
        public Task<string> CreateDownloadUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken) =>
            Task.FromResult("https://download.test/" + objectKey);
        public Task<ObjectMetadata?> GetMetadataAsync(string objectKey, CancellationToken cancellationToken) =>
            Task.FromResult<ObjectMetadata?>(new ObjectMetadata(100, "application/pdf", "etag"));
        public Task<ObjectMetadata> PutObjectAsync(string objectKey, string contentType, Stream content, CancellationToken cancellationToken) =>
            Task.FromResult(new ObjectMetadata(100, contentType, "etag"));
        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class AllowedSubscription : ISubscriptionService
    {
        public Task EnsureNewPaidOperationAllowedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStudentCapacityAsync(int additionalStudents, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStaffCapacityAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PlanResponse>>([]);
        public Task<SubscriptionResponse?> GetAsync(CancellationToken cancellationToken) => Task.FromResult<SubscriptionResponse?>(null);
        public Task<SubscriptionResponse> ChangeForTenantAsync(Guid tenantId, ChangeSubscriptionRequest request, Guid actorUserId, CancellationToken cancellationToken) =>
            throw new NotImplementedException();
        public Task<SubscriptionResponse> EvaluateCurrentTenantAsync(CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }
}
