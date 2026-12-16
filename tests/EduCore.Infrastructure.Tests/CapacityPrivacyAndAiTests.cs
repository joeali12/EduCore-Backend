using System.Text.Json;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Academic;
using EduCore.Contracts.Common;
using EduCore.Contracts.Exams;
using EduCore.Contracts.Learning;
using EduCore.Contracts.Subscriptions;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.BackgroundJobs;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class CapacityPrivacyAndAiTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Concurrent_student_creates_cannot_exceed_the_plan_limit()
    {
        var tenantId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await SeedPlanAsync(tenantId, maxStudents: 1, maxStaff: 10, aiQuota: 10);

        var first = await OpenTenantAsync(tenantId, Guid.NewGuid(), []);
        await using var firstDb = first.Db;
        var second = await OpenTenantAsync(tenantId, Guid.NewGuid(), []);
        await using var secondDb = second.Db;
        var firstService = CreateStudentService(firstDb, first.Context);
        var secondService = CreateStudentService(secondDb, second.Context);

        async Task<object> Attempt(StudentService service, string code)
        {
            try
            {
                return await service.CreateAsync(new CreateStudentRequest(
                    $"Student {code}", code, null, null, null, null, null, null), CancellationToken.None);
            }
            catch (DomainException exception)
            {
                return exception;
            }
        }

        var outcomes = await Task.WhenAll(
            Attempt(firstService, "LIMIT-1"),
            Attempt(secondService, "LIMIT-2"));

        Assert.Single(outcomes.OfType<StudentResponse>());
        var rejected = Assert.Single(outcomes.OfType<DomainException>());
        Assert.Equal("PLAN_STUDENT_LIMIT_REACHED", rejected.Code);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM academic.students WHERE tenant_id=@tenant AND status <> 'Archived'",
            new { tenant = tenantId }));
    }

    [Theory]
    [InlineData("Active")]
    [InlineData("Inactive")]
    public async Task Reactivating_an_archived_student_cannot_exceed_the_plan_limit(string targetStatus)
    {
        var tenantId = Guid.NewGuid();
        var activeStudent = Guid.NewGuid();
        var archivedStudent = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await SeedPlanAsync(tenantId, maxStudents: 1, maxStaff: 10, aiQuota: 10);
        await postgres.ExecuteAsync("""
            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@active,'CAP-ACTIVE','Active Student','Active',CURRENT_DATE,@tenant,now(),now()),
                   (@archived,'CAP-ARCHIVED','Archived Student','Archived',CURRENT_DATE,@tenant,now(),now());
            """, new { active = activeStudent, archived = archivedStudent, tenant = tenantId });

        var opened = await OpenTenantAsync(tenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateStudentService(db, opened.Context);

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.UpdateAsync(archivedStudent,
                new UpdateStudentRequest(null, null, null, null, null, targetStatus, null),
                CancellationToken.None));

        Assert.Equal("PLAN_STUDENT_LIMIT_REACHED", rejected.Code);
        Assert.Equal("Archived", await postgres.ReadAsync<string>(
            "SELECT status FROM academic.students WHERE id=@id", new { id = archivedStudent }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM academic.students WHERE tenant_id=@tenant AND status <> 'Archived'",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Updating_a_student_to_archived_is_rejected_when_an_active_enrollment_exists()
    {
        var tenantId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@student,'CAP-ARCHIVE','Archive Student','Active',CURRENT_DATE,@tenant,now(),now());
            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@group,'Archive Group',0,'Active','2026-2027',@user,@tenant,now(),now());
            INSERT INTO academic.enrollments
                (id,student_id,group_id,enrolled_at,status,tenant_id,created_at,updated_at)
            VALUES (@enrollment,@student,@group,CURRENT_DATE,'Active',@tenant,now(),now());
            """, new
        {
            student = studentId,
            group = groupId,
            enrollment = Guid.NewGuid(),
            user = Guid.NewGuid(),
            tenant = tenantId
        });

        var opened = await OpenTenantAsync(tenantId, Guid.NewGuid(), []);
        await using var db = opened.Db;
        var service = CreateStudentService(db, opened.Context);

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.UpdateAsync(studentId,
                new UpdateStudentRequest(null, null, null, null, null, "Archived", null),
                CancellationToken.None));

        Assert.Equal("STUDENT_HAS_ACTIVE_ENROLLMENTS", rejected.Code);
        Assert.Equal("Active", await postgres.ReadAsync<string>(
            "SELECT status FROM academic.students WHERE id=@id", new { id = studentId }));
    }

    [Fact]
    public async Task Concurrent_enrollments_cannot_exceed_group_capacity()
    {
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var studentA = Guid.NewGuid();
        var studentB = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,full_name,password_hash,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@user,@email,@email,'Capacity Owner','test-hash','Active',true,0,now(),now());
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,tenant_id,created_at,updated_at)
            VALUES (@membership,@user,'Owner','Active',1,'[]'::jsonb,now(),@tenant,now(),now());
            INSERT INTO academic.groups
                (id,name,monthly_fee,capacity,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,'Capacity Group',0,1,'Active','2026-2027',@user,@tenant,now(),now());
            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@a,'CAP-A','Capacity A','Active',CURRENT_DATE,@tenant,now(),now()),
                   (@b,'CAP-B','Capacity B','Active',CURRENT_DATE,@tenant,now(),now());
            """, new
        {
            id = groupId,
            user = userId,
            email = $"capacity-owner-{userId:N}@educore.test",
            membership = Guid.NewGuid(),
            tenant = tenantId,
            a = studentA,
            b = studentB
        });

        var first = await OpenTenantAsync(tenantId, userId, PermissionCatalog.ForRole(MembershipRole.Owner));
        await using var firstDb = first.Db;
        var second = await OpenTenantAsync(tenantId, userId, PermissionCatalog.ForRole(MembershipRole.Owner));
        await using var secondDb = second.Db;
        var firstService = CreateGroupService(firstDb, first.Context);
        var secondService = CreateGroupService(secondDb, second.Context);

        async Task<object> Attempt(GroupService service, Guid studentId)
        {
            try
            {
                await service.EnrollAsync(groupId, studentId, CancellationToken.None);
                return true;
            }
            catch (DomainException exception)
            {
                return exception;
            }
        }

        var outcomes = await Task.WhenAll(
            Attempt(firstService, studentA),
            Attempt(secondService, studentB));

        Assert.Single(outcomes.OfType<bool>());
        var rejected = Assert.Single(outcomes.OfType<DomainException>());
        Assert.Equal("GROUP_CAPACITY_REACHED", rejected.Code);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM academic.enrollments WHERE group_id=@group AND status='Active'",
            new { group = groupId }));
    }

    [Fact]
    public async Task Concurrent_ai_queue_requests_cannot_exceed_the_monthly_quota()
    {
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await SeedPlanAsync(tenantId, maxStudents: 100, maxStaff: 100, aiQuota: 1);
        await postgres.ExecuteAsync("""
            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,'AI Group',0,'Active','2026-2027',@user,@tenant,now(),now());
            """, new { id = groupId, user = Guid.NewGuid(), tenant = tenantId });

        var provider = new RecordingAiProvider();
        var first = await OpenTenantAsync(tenantId, Guid.NewGuid(), [PermissionNames.AiGenerate]);
        await using var firstDb = first.Db;
        var second = await OpenTenantAsync(tenantId, Guid.NewGuid(), [PermissionNames.AiGenerate]);
        await using var secondDb = second.Db;
        var request = new CreateAiExamRequest(groupId, "Math", "Fractions", 2, 10m, null);
        var firstService = CreateAiService(firstDb, first.Context, provider);
        var secondService = CreateAiService(secondDb, second.Context, provider);

        async Task<object> Attempt(AiService service)
        {
            try
            {
                return await service.QueueExamAsync(request, CancellationToken.None);
            }
            catch (DomainException exception)
            {
                return exception;
            }
        }

        var outcomes = await Task.WhenAll(Attempt(firstService), Attempt(secondService));

        Assert.Single(outcomes.OfType<AiJobResponse>());
        var rejected = Assert.Single(outcomes.OfType<DomainException>());
        Assert.Equal("AI_QUOTA_EXCEEDED", rejected.Code);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM learning.ai_jobs WHERE tenant_id=@tenant",
            new { tenant = tenantId }));
        Assert.Equal(0, provider.GenerateCalls);
    }

    [Theory]
    [InlineData("Email the guardian at parent@example.com")]
    [InlineData("Call the guardian on +20 100 123 4567")]
    [InlineData("Guardian phone: 01001234567")]
    [InlineData("Student code STU-000123")]
    [InlineData("student id: 42")]
    public void Recognizable_student_or_guardian_identifiers_are_rejected_without_echoing_the_input(string prompt)
    {
        var exception = Assert.Throws<DomainException>(() => AiInputPrivacy.EnsureAllowed(prompt));

        Assert.Equal("AI_INPUT_PERSONAL_DATA", exception.Code);
        Assert.DoesNotContain(prompt, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Grade 8 fractions, academic year 2026-2027")]
    [InlineData("Explain photosynthesis with three examples")]
    [InlineData("Create 10 questions worth 100 marks")]
    public void Ordinary_curriculum_text_is_allowed(string prompt) =>
        AiInputPrivacy.EnsureAllowed(prompt);

    [Fact]
    public async Task Ai_queue_rejects_personal_data_before_persisting_a_job()
    {
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await SeedPlanAsync(tenantId, maxStudents: 100, maxStaff: 100, aiQuota: 10);
        await postgres.ExecuteAsync("""
            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,'AI Group',0,'Active','2026-2027',@user,@tenant,now(),now());
            """, new { id = groupId, user = Guid.NewGuid(), tenant = tenantId });

        var opened = await OpenTenantAsync(tenantId, Guid.NewGuid(), [PermissionNames.AiGenerate]);
        await using var db = opened.Db;
        var service = CreateAiService(db, opened.Context, new RecordingAiProvider());

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.QueueExamAsync(new CreateAiExamRequest(groupId, "Math", "Fractions", 2, 10m,
                "Include the guardian email parent@example.com"), CancellationToken.None));

        Assert.Equal("AI_INPUT_PERSONAL_DATA", rejected.Code);
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM learning.ai_jobs WHERE tenant_id=@tenant", new { tenant = tenantId }));
    }

    [Fact]
    public async Task Ai_generation_rejects_personal_data_hidden_in_the_group_subject()
    {
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await SeedPlanAsync(tenantId, 100, 100, 10);
        await postgres.ExecuteAsync("""
            INSERT INTO academic.groups
                (id,name,subject,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@id,'Subject Privacy Group','Guardian phone 01012345678',0,'Active','2026-2027',@user,@tenant,now(),now());
            """, new { id = groupId, user = Guid.NewGuid(), tenant = tenantId });

        var opened = await OpenTenantAsync(tenantId, Guid.NewGuid(), [PermissionNames.ExamsWrite]);
        await using var db = opened.Db;
        var service = CreateExamService(db, opened.Context);

        var rejected = await Assert.ThrowsAsync<DomainException>(() => service.CreateAsync(
            new CreateExamRequest(groupId, "Fractions", "Generate three examples", [], true, "Grade 8 fractions"),
            CancellationToken.None));

        Assert.Equal("AI_INPUT_PERSONAL_DATA", rejected.Code);
        Assert.DoesNotContain("01012345678", rejected.Message, StringComparison.Ordinal);
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM exams.exams WHERE tenant_id=@tenant", new { tenant = tenantId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM learning.ai_jobs WHERE tenant_id=@tenant", new { tenant = tenantId }));
    }

    [Fact]
    public async Task Ai_review_cannot_reapprove_an_exam_approved_by_a_concurrent_direct_approval()
    {
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var examId = Guid.NewGuid();
        var aiJobId = Guid.NewGuid();
        var reviewerId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await SeedPlanAsync(tenantId, 100, 100, 10);
        await postgres.ExecuteAsync("""
            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@group,'Race Group',0,'Active','2026-2027',@reviewer,@tenant,now(),now());
            INSERT INTO learning.ai_jobs
                (id,job_type,status,input_json,output_json,prompt_tokens,completion_tokens,cost_usd,
                 requested_by_user_id,retention_delete_after,tenant_id,created_at,updated_at)
            VALUES (@job,'ExamGeneration','Completed',CAST(@input AS jsonb),CAST(@output AS jsonb),10,20,0.01,
                    @reviewer,now()+interval '30 days',@tenant,now(),now());
            INSERT INTO exams.exams
                (id,group_id,title,instructions,total_marks,status,source,ai_job_id,created_by_user_id,
                 approved_by_user_id,approved_at,tenant_id,created_at,updated_at)
            VALUES (@exam,@group,'Race Draft','Answer all',5,'Approved','Ai',@job,@reviewer,
                    @reviewer,now(),@tenant,now(),now());
            """, new
        {
            group = groupId,
            reviewer = reviewerId,
            tenant = tenantId,
            job = aiJobId,
            exam = examId,
            input = JsonSerializer.Serialize(new { groupId, examId }),
            output = JsonSerializer.Serialize(new
            {
                title = "Race Draft",
                instructions = "Answer all",
                questions = new[] { new { text = "What is 2 + 2?", marks = 5m, answerKey = "4" } }
            })
        });

        var opened = await OpenTenantAsync(tenantId, reviewerId, [PermissionNames.ExamsApprove]);
        await using var db = opened.Db;
        var service = CreateAiService(db, opened.Context, new RecordingAiProvider());

        var rejected = await Assert.ThrowsAsync<DomainException>(() =>
            service.ReviewAsync(aiJobId, new ReviewAiJobRequest(true, null), CancellationToken.None));

        Assert.Equal("AI_EXAM_ALREADY_APPROVED", rejected.Code);
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='ai.exam.approved'",
            new { tenant = tenantId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.outbox_events WHERE tenant_id=@tenant AND event_type='ExamApproved'",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Platform_operator_status_does_not_bypass_ai_exam_approval_permission()
    {
        var tenantId = Guid.NewGuid();
        var aiJobId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var operatorUserId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,full_name,status,email_confirmed,failed_login_count,created_at,updated_at)
            VALUES (@operatorUser,@email,@email,'Operator Member','Active',true,0,now(),now());
            INSERT INTO tenancy.memberships
                (id,user_id,role,status,permissions_version,permissions,accepted_at,
                 tenant_id,created_at,updated_at)
            VALUES (@membership,@operatorUser,'Secretary','Active',1,'[]'::jsonb,now(),@tenant,now(),now());
            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@group,'AI Approval Group',0,'Active','2026-2027',@user,@tenant,now(),now());
            INSERT INTO learning.ai_jobs
                (id,job_type,status,input_json,output_json,prompt_tokens,completion_tokens,cost_usd,
                 requested_by_user_id,retention_delete_after,tenant_id,created_at,updated_at)
            VALUES (@id,'ExamGeneration','Completed',CAST(@input AS jsonb),CAST(@output AS jsonb),10,20,0.01,
                    @user,now()+interval '30 days',@tenant,now(),now());
            """, new
        {
            id = aiJobId,
            group = groupId,
            user = Guid.NewGuid(),
            operatorUser = operatorUserId,
            membership = Guid.NewGuid(),
            email = $"operator-{operatorUserId:N}@example.test",
            tenant = tenantId,
            input = JsonSerializer.Serialize(new { groupId, examId = (Guid?)null }),
            output = JsonSerializer.Serialize(new
            {
                title = "Operator Draft",
                instructions = "Answer all questions",
                questions = new[] { new { text = "What is 2 + 2?", marks = 5m, answerKey = "4" } }
            })
        });

        var opened = await OpenTenantAsync(tenantId, operatorUserId, [PermissionNames.AiGenerate]);
        opened.Context.SetUser(operatorUserId, isPlatformOperator: true);
        await using var db = opened.Db;
        var service = CreateAiService(db, opened.Context, new RecordingAiProvider());

        var denied = await Assert.ThrowsAsync<DomainException>(() =>
            service.ReviewAsync(aiJobId, new ReviewAiJobRequest(true, null), CancellationToken.None));

        Assert.Equal("EXAM_APPROVAL_FORBIDDEN", denied.Code);
        Assert.Equal("Completed", await postgres.ReadAsync<string>(
            "SELECT status FROM learning.ai_jobs WHERE id=@id", new { id = aiJobId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM exams.exams WHERE tenant_id=@tenant", new { tenant = tenantId }));
        Assert.Equal(0L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='ai.exam.approved'",
            new { tenant = tenantId }));
    }

    [Fact]
    public async Task Worker_rechecks_privacy_before_dispatch_and_never_sends_the_prompt()
    {
        var tenantId = Guid.NewGuid();
        var aiJobId = Guid.NewGuid();
        var queueJobId = Guid.NewGuid();
        await SeedTenantAsync(tenantId);
        await postgres.ExecuteAsync("""
            INSERT INTO learning.ai_jobs
                (id,job_type,status,input_json,prompt_tokens,completion_tokens,cost_usd,
                 requested_by_user_id,retention_delete_after,tenant_id,created_at,updated_at)
            VALUES (@id,'ExamGeneration','Queued',CAST(@input AS jsonb),0,0,0,@user,
                    now()+interval '30 days',@tenant,now(),now());
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,created_at)
            VALUES (@queue,@tenant,'ai.exam.generate',CAST(@payload AS jsonb),'Queued',0,1,now(),now(),now());
            """, new
        {
            id = aiJobId,
            queue = queueJobId,
            user = Guid.NewGuid(),
            tenant = tenantId,
            input = JsonSerializer.Serialize(new
            {
                subject = "Math",
                topic = "Fractions for parent@example.com",
                questionCount = 2,
                totalMarks = 10
            }),
            payload = JsonSerializer.Serialize(new { aiJobId })
        });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var provider = new RecordingAiProvider();
        var processor = new BackgroundJobProcessor(db, context, provider, new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), null!,
            new AuditWriter(db, postgres.Clock), postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);

        Assert.True(await processor.ProcessNextAsync("privacy-worker", CancellationToken.None));

        Assert.Equal(0, provider.GenerateCalls);
        Assert.Equal("Failed", await postgres.ReadAsync<string>(
            "SELECT status FROM learning.ai_jobs WHERE id=@id", new { id = aiJobId }));
        var error = await postgres.ReadAsync<string>(
            "SELECT error FROM learning.ai_jobs WHERE id=@id", new { id = aiJobId });
        Assert.DoesNotContain("parent@example.com", error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("DeadLettered", await postgres.ReadAsync<string>(
            "SELECT status FROM platform.background_jobs WHERE id=@id", new { id = queueJobId }));
    }

    [Fact]
    public async Task Ai_generation_worker_completes_the_job_and_replaces_draft_questions()
    {
        var fixture = await postgres.SeedDraftExamAsync();
        var aiJobId = Guid.NewGuid();
        var queueJobId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO learning.ai_jobs
                (id,job_type,status,input_json,prompt_tokens,completion_tokens,cost_usd,
                 requested_by_user_id,retention_delete_after,tenant_id,created_at,updated_at)
            VALUES (@id,'ExamGeneration','Queued',CAST(@input AS jsonb),0,0,0,@user,
                    now()+interval '30 days',@tenant,now(),now());
            INSERT INTO platform.background_jobs
                (id,tenant_id,job_type,payload_json,status,attempts,max_attempts,scheduled_at,next_attempt_at,created_at)
            VALUES (@queue,@tenant,'ai.exam.generate',CAST(@payload AS jsonb),'Queued',0,5,now(),now(),now());
            """, new
        {
            id = aiJobId,
            queue = queueJobId,
            user = fixture.UserId,
            tenant = fixture.TenantId,
            input = JsonSerializer.Serialize(new
            {
                examId = fixture.ExamId,
                groupId = fixture.GroupId,
                subject = "Math",
                topic = "Fractions",
                questionCount = 3,
                totalMarks = 30,
                instructions = "Show your work"
            }),
            payload = JsonSerializer.Serialize(new { aiJobId })
        });

        var context = new TenantContext();
        await using var db = postgres.CreateAppContext(context);
        var provider = new RecordingAiProvider();
        var processor = new BackgroundJobProcessor(db, context, provider, new NoopEmailProvider(),
            new NoopSmsProvider(), new NoopWhatsAppProvider(), new NoopObjectStorage(), null!,
            new AuditWriter(db, postgres.Clock), postgres.Clock, NullLogger<BackgroundJobProcessor>.Instance);

        Assert.True(await processor.ProcessNextAsync("ai-worker", CancellationToken.None));

        Assert.Equal(1, provider.GenerateCalls);
        Assert.Equal("Show your work", provider.LastRequest!.Instructions);
        Assert.Equal("Completed", await postgres.ReadAsync<string>(
            "SELECT status FROM learning.ai_jobs WHERE id=@id", new { id = aiJobId }));
        Assert.NotNull(await postgres.ReadAsync<string>(
            "SELECT output_json::text FROM learning.ai_jobs WHERE id=@id", new { id = aiJobId }));
        Assert.Equal(3L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM exams.exam_questions WHERE exam_id=@exam AND tenant_id=@tenant",
            new { exam = fixture.ExamId, tenant = fixture.TenantId }));
        Assert.Equal(30m, await postgres.ReadAsync<decimal>(
            "SELECT total_marks FROM exams.exams WHERE id=@id", new { id = fixture.ExamId }));
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='ai.exam.generated'",
            new { tenant = fixture.TenantId }));
    }

    [Fact]
    public async Task Print_tokens_are_hashed_rotated_and_resolve_the_exam_and_student()
    {
        var fixture = await postgres.SeedPrintableExamAsync();
        var opened = await OpenTenantAsync(fixture.TenantId, fixture.UserId,
            [PermissionNames.ExamsRead, PermissionNames.ExamsWrite]);
        await using var db = opened.Db;
        var service = CreateExamService(db, opened.Context);

        var first = await service.CreatePrintAssignmentsAsync(fixture.ExamId, CancellationToken.None);
        var assignment = Assert.Single(first.Assignments);
        Assert.False(string.IsNullOrWhiteSpace(assignment.QrToken));
        Assert.StartsWith("https://api.test/api/v1/print/exams/", assignment.PrintUrl, StringComparison.Ordinal);
        Assert.Equal(1L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM exams.exam_print_assignments WHERE tenant_id=@tenant AND exam_id=@exam",
            new { tenant = fixture.TenantId, exam = fixture.ExamId }));
        Assert.NotEqual(assignment.QrToken, await postgres.ReadAsync<string>(
            "SELECT token_hash FROM exams.exam_print_assignments WHERE tenant_id=@tenant AND exam_id=@exam",
            new { tenant = fixture.TenantId, exam = fixture.ExamId }));

        var printable = await service.ResolvePrintAsync(assignment.QrToken, CancellationToken.None);
        Assert.Equal("Printable Exam", printable.ExamTitle);
        Assert.Equal("Printable Student", printable.StudentName);
        Assert.Equal(2, printable.Questions.Count);
        Assert.False(string.IsNullOrWhiteSpace(printable.QrPngBase64));

        var second = await service.CreatePrintAssignmentsAsync(fixture.ExamId, CancellationToken.None);
        var rotated = Assert.Single(second.Assignments);
        Assert.NotEqual(assignment.QrToken, rotated.QrToken);
        var invalid = await Assert.ThrowsAsync<DomainException>(() =>
            service.ResolvePrintAsync(assignment.QrToken, CancellationToken.None));
        Assert.Equal("PRINT_TOKEN_INVALID", invalid.Code);
        Assert.Equal("Printable Exam",
            (await service.ResolvePrintAsync(rotated.QrToken, CancellationToken.None)).ExamTitle);
        Assert.Equal(2L, await postgres.ReadAsync<long>(
            "SELECT count(*) FROM platform.audit_logs WHERE tenant_id=@tenant AND action='exam.print_assignments.created'",
            new { tenant = fixture.TenantId }));
    }

    private async Task SeedTenantAsync(Guid tenantId) =>
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,
                 academic_year_start_day,created_at,updated_at)
            VALUES (@id,'Capacity Tenant',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,now(),now())
            """, new { id = tenantId, slug = $"c{tenantId:N}"[..12] });

    private async Task SeedPlanAsync(Guid tenantId, int maxStudents, int maxStaff, int aiQuota)
    {
        var planId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO subscriptions.plans
                (id,code,name,monthly_price,currency,ai_monthly_quota,max_students,max_staff,
                 is_active,created_at,updated_at)
            VALUES (@id,@code,'Test Plan',0,'EGP',@ai,@students,@staff,true,now(),now());
            INSERT INTO subscriptions.tenant_subscriptions
                (id,plan_id,status,current_period_start,current_period_end,next_billing_date,
                 tenant_id,created_at,updated_at)
            VALUES (@subscription,@plan,'Active',CURRENT_DATE,CURRENT_DATE + 30,CURRENT_DATE + 30,
                    @tenant,now(),now());
            """, new
        {
            id = planId,
            code = $"test-{planId:N}"[..24],
            ai = aiQuota,
            students = maxStudents,
            staff = maxStaff,
            subscription = Guid.NewGuid(),
            plan = planId,
            tenant = tenantId
        });
    }

    private async Task<(EduCoreDbContext Db, TenantContext Context)> OpenTenantAsync(
        Guid tenantId,
        Guid userId,
        IReadOnlyCollection<string> permissions)
    {
        var context = new TenantContext();
        context.SetUser(userId, false);
        context.SetTenant(tenantId, 1, permissions);
        var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            tenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)",
            userId.ToString());
        return (db, context);
    }

    private StudentService CreateStudentService(EduCoreDbContext db, TenantContext context)
    {
        var audit = new AuditWriter(db, postgres.Clock);
        var subscriptions = new SubscriptionService(db, context, audit, postgres.Clock);
        return new StudentService(db, context, audit, new EfUnitOfWork(db), subscriptions,
            new NumberSequence(db, context), null, postgres.Clock);
    }

    private GroupService CreateGroupService(EduCoreDbContext db, TenantContext context) =>
        new(db, context, new AuditWriter(db, postgres.Clock), new EfUnitOfWork(db));

    private AiService CreateAiService(EduCoreDbContext db, TenantContext context, IAiProvider provider)
    {
        var audit = new AuditWriter(db, postgres.Clock);
        var subscriptions = new SubscriptionService(db, context, audit, postgres.Clock);
        return new AiService(db, context, audit, new OutboxWriter(db, postgres.Clock),
            new BackgroundJobQueue(db, postgres.Clock), new EfUnitOfWork(db),
            new AiQuotaService(db, subscriptions, context, postgres.Clock), provider, postgres.Clock);
    }

    private ExamService CreateExamService(EduCoreDbContext db, TenantContext context)
    {
        var audit = new AuditWriter(db, postgres.Clock);
        return new ExamService(db, context, audit, new OutboxWriter(db, postgres.Clock),
            new BackgroundJobQueue(db, postgres.Clock), new EfUnitOfWork(db),
            new AiQuotaService(db, new NoopSubscriptionService(), context, postgres.Clock),
            new OpaqueTokenService(),
            Microsoft.Extensions.Options.Options.Create(new PlatformOptions
            {
                PublicApiBaseUrl = "https://api.test"
            }), postgres.Clock);
    }

    private sealed class RecordingAiProvider : IAiProvider
    {
        private int _generateCalls;

        public string Name => "recording-ai";
        public bool IsConfigured => true;
        public int GenerateCalls => Volatile.Read(ref _generateCalls);
        public AiExamRequest? LastRequest { get; private set; }

        public Task<AiExamResult> GenerateExamAsync(AiExamRequest request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _generateCalls);
            LastRequest = request;
            return Task.FromResult(new AiExamResult("""
                {
                  "title": "Generated Exam",
                  "instructions": "Answer all questions",
                  "questions": [
                    { "text": "What is 1 + 1?", "marks": 10, "answerKey": "2" },
                    { "text": "What is 2 + 2?", "marks": 10, "answerKey": "4" },
                    { "text": "What is 3 + 3?", "marks": 10, "answerKey": "6" }
                  ]
                }
                """, "test-model", 10, 20, 0.01m));
        }

        public Task<AiAskResult> AskAsync(AiAskRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(new AiAskResult("test answer", "test-model"));
    }

    private sealed class NoopEmailProvider : IEmailProvider
    {
        public string Name => "noop-email";
        public bool IsConfigured => false;
        public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class NoopSmsProvider : ISmsProvider
    {
        public string Name => "noop-sms";
        public bool IsConfigured => false;
        public Task<ProviderSendResult> SendAsync(string to, string body, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class NoopWhatsAppProvider : IWhatsAppProvider
    {
        public string Name => "noop-whatsapp";
        public bool IsConfigured => false;
        public Task<ProviderSendResult> SendAsync(string to, string template,
            IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class NoopObjectStorage : IObjectStorage
    {
        public string Name => "noop-storage";
        public bool IsConfigured => false;
        public Task<ObjectUploadTicket> CreateUploadUrlAsync(string objectKey, string contentType,
            TimeSpan lifetime, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<string> CreateDownloadUrlAsync(string objectKey, TimeSpan lifetime,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ObjectMetadata?> GetMetadataAsync(string objectKey,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ObjectMetadata> PutObjectAsync(string objectKey, string contentType, Stream content,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class NoopSubscriptionService : ISubscriptionService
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
