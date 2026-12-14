using System.Text.Json;
using EduCore.Application.Abstractions;
using EduCore.Application.Common;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Learning;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Exams;
using EduCore.Domain.Learning;
using EduCore.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed class AiService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IOutboxWriter outbox,
    IBackgroundJobQueue jobs,
    IUnitOfWork unitOfWork,
    AiQuotaService quota,
    IAiProvider aiProvider,
    IClock clock) : IAiService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Queues a teacher exam draft for S2S generation (HttpAiProvider → AI-Final
    /// <c>/api/ai/exams/generate</c>). Student quiz attempts and hint/coach chat
    /// are not implemented here — use EduCore-AI-Final student/chat routes.
    /// </summary>
    public async Task<AiJobResponse> QueueExamAsync(CreateAiExamRequest request, CancellationToken cancellationToken)
    {
        if (!aiProvider.IsConfigured)
        {
            throw new ProviderNotConfiguredException("OpenAI");
        }
        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Topic))
        {
            throw new DomainException("INVALID_AI_REQUEST", "Subject and topic are required.");
        }
        if (request.QuestionCount is < 1 or > 50)
        {
            throw new DomainException("INVALID_AI_REQUEST", "Question count must be between 1 and 50.");
        }
        if (request.TotalMarks <= 0)
        {
            throw new DomainException("INVALID_AI_REQUEST", "Total marks must be greater than zero.");
        }

        // Reject recognizable student/guardian identifiers before an AI job is
        // persisted or any provider is contacted.
        AiInputPrivacy.EnsureAllowed(
            request.Subject, request.Topic, request.Instructions, request.SourceMaterial);

        var group = await TeacherScope.Groups(db, tenantContext).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == request.GroupId, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        if (group.Status != GroupStatus.Active)
        {
            throw new DomainException("GROUP_NOT_ACTIVE", "AI drafts can only be generated for active groups.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // Quota reservation and job insertion share one transaction so
            // concurrent queue requests cannot exceed the monthly limit.
            await quota.EnsureAvailableAsync(cancellationToken);

            var job = new AiJob
            {
                TenantId = tenantId,
                GroupId = group.Id,
                JobType = "ExamGeneration",
                Status = AiJobStatus.Queued,
                InputJson = JsonSerializer.Serialize(new
                {
                    groupId = group.Id,
                    request.Subject,
                    request.Topic,
                    request.QuestionCount,
                    request.TotalMarks,
                    request.Instructions,
                    // Optional grounding text for AI-Final; quiz/hint UX stays on AI-Final.
                    sourceMaterial = string.IsNullOrWhiteSpace(request.SourceMaterial)
                        ? await LoadNoteTextAsync(group.Id, false, cancellationToken)
                        : request.SourceMaterial.Trim()
                }, JsonOptions),
                RequestedByUserId = userId,
                RetentionDeleteAfter = now.AddDays(30),
                CreatedAt = now,
                UpdatedAt = now
            };
            db.AiJobs.Add(job);
            await db.SaveChangesAsync(cancellationToken);
            await jobs.EnqueueAsync(tenantId, "ai.exam.generate", new { aiJobId = job.Id },
                null, $"ai.exam.generate:{job.Id}", cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "ai.exam.queued", "AiJob", job.Id,
                null, new { request.Subject, request.Topic, request.QuestionCount }, null, null, cancellationToken);
            await outbox.EnqueueAsync(tenantId, "AiExamQueued", "AiJob", job.Id, new { job.Id }, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(job);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<AskAiResponse> AskAsync(AskAiRequest request, CancellationToken cancellationToken)
    {
        if (!aiProvider.IsConfigured)
        {
            throw new ProviderNotConfiguredException("OpenAI");
        }

        if (string.IsNullOrWhiteSpace(request.Question))
        {
            throw new DomainException("INVALID_AI_REQUEST", "A question is required.");
        }

        AiInputPrivacy.EnsureAllowed(request.Question, request.Subject);
        var isStudent = await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Student, cancellationToken);
        var question = request.Question.Trim();
        var aboutOps = LooksLikeOperationsQuestion(question);
        var aboutLesson = LooksLikeLessonQuestion(question);
        var notes = aboutOps ? "" : await LoadNoteTextAsync(null, isStudent, cancellationToken);
        var memory = aboutLesson && !aboutOps
            ? ""
            : await BuildAccountMemoryAsync(isStudent, aboutOps, cancellationToken);
        var style = isStudent
            ? "إتكلم عامية مصرية قحّة زي أصحاب المذاكرة. افهم الاختصار والسخرية والعربيزي. متكتبش فصحى. لو ناقص اسأل. متفرغش الدرس."
            : "إتكلم عامية مصرية قحّة زي زميل في السنتر. افهم السياق والاختصار. متكتبش فصحى خدمة عملاء. متسردش الكشف إلا لو طلب.";
        var parts = new List<string> { style };
        if (!string.IsNullOrWhiteSpace(notes))
        {
            parts.Add(notes.Length > 12_000 ? notes[..12_000] : notes);
        }

        if (!string.IsNullOrWhiteSpace(memory))
        {
            parts.Add(memory);
        }

        if (!string.IsNullOrWhiteSpace(request.SourceMaterial))
        {
            parts.Add(request.SourceMaterial.Trim());
        }

        var material = string.Join("\n\n", parts);
        if (material.Length > 20_000)
        {
            material = material[..20_000];
        }
        var history = (request.History ?? [])
            .Where(turn => !string.IsNullOrWhiteSpace(turn.Role) && !string.IsNullOrWhiteSpace(turn.Content))
            .Take(8)
            .Select(turn => new AiAskTurn(turn.Role.Trim(), turn.Content.Trim()[..Math.Min(turn.Content.Trim().Length, 800)]))
            .ToList();
        var result = await aiProvider.AskAsync(
            new AiAskRequest(question, material, request.Subject, history, isStudent ? "student" : "teacher"),
            cancellationToken);
        return new AskAiResponse(result.Answer, result.Model);
    }

    private async Task<string> LoadNoteTextAsync(Guid? groupId, bool isStudent, CancellationToken cancellationToken)
    {
        var query = db.FileObjects.AsNoTracking().Where(file =>
            file.Status == FileStatus.Uploaded &&
            file.ExtractedText != null &&
            file.ExtractedText != "");
        if (groupId is { } scopedGroupId)
        {
            query = query.Where(file => file.GroupId == scopedGroupId);
        }
        else if (isStudent)
        {
            query = query.Where(file =>
                file.GroupId != null &&
                TeacherScope.Groups(db, tenantContext).Any(group => group.Id == file.GroupId));
        }
        else
        {
            query = query.Where(file =>
                file.GroupId == null ||
                TeacherScope.Groups(db, tenantContext).Any(group => group.Id == file.GroupId));
        }

        var rows = await query
            .OrderByDescending(file => file.UpdatedAt)
            .Take(24)
            .Select(file => file.ExtractedText!)
            .ToListAsync(cancellationToken);
        var parts = new List<string>();
        var used = 0;
        foreach (var raw in rows)
        {
            var chunk = raw.Trim();
            if (chunk.Length > 8000)
            {
                chunk = chunk[..8000];
            }

            if (used + chunk.Length > 60_000)
            {
                break;
            }

            used += chunk.Length;
            parts.Add("مذكرة:\n" + chunk);
        }

        return string.Join("\n\n", parts);
    }

    private static bool LooksLikeOperationsQuestion(string question)
    {
        string[] hints =
        [
            "طالب", "طلاب", "عيال", "مستحق", "تحصيل", "فلوس", "دفع", "فاتور", "مجموعة", "حضور", "درجة", "درجات",
            "امتحان", "نتائج", "سكرتير", "ولي"
        ];
        return hints.Any(hint => question.Contains(hint, StringComparison.OrdinalIgnoreCase));
    }

    private static bool LooksLikeLessonQuestion(string question)
    {
        string[] hints =
        [
            "اشرح", "لخص", "لمح", "لمّح", "مذكر", "درس", "سؤال", "راجع", "ذاكر", "امتحنني", "اختبر",
            "فهمني", "وريني", "ورّيني", "ازاي", "ايه يعني", "مش فاهم"
        ];
        return hints.Any(hint => question.Contains(hint, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<string> BuildAccountMemoryAsync(bool isStudent, bool includeRoster, CancellationToken cancellationToken)
    {
        var groups = await TeacherScope.Groups(db, tenantContext).AsNoTracking()
            .Where(group => group.Status != GroupStatus.Archived)
            .Select(group => new { group.Name, group.Subject })
            .Take(20)
            .ToListAsync(cancellationToken);
        var groupLine = groups.Count == 0
            ? "لا توجد مجموعات ظاهرة لهذا الحساب."
            : string.Join("؛ ", groups.Select(group =>
                string.IsNullOrWhiteSpace(group.Subject) ? group.Name : $"{group.Name} / {group.Subject}"));

        if (isStudent)
        {
            var me = await TeacherScope.Students(db, tenantContext).AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);
            var name = me?.FullName ?? "طالب";
            var marks = me is null
                ? []
                : await (
                    from mark in db.ExamMarks.AsNoTracking()
                    join exam in TeacherScope.Exams(db, tenantContext) on mark.ExamId equals exam.Id
                    where mark.StudentId == me.Id
                    orderby mark.GradedAt descending
                    select new { exam.Title, mark.Score, exam.TotalMarks }
                ).Take(8).ToListAsync(cancellationToken);
            var markLine = marks.Count == 0
                ? "لا توجد درجات مسجلة بعد."
                : string.Join("؛ ", marks.Select(mark => $"{mark.Title}: {mark.Score:0.##}/{mark.TotalMarks:0.##}"));
            var due = me is null
                ? 0m
                : await db.Invoices.AsNoTracking()
                    .Where(invoice => invoice.StudentId == me.Id &&
                        (invoice.Status == InvoiceStatus.Issued || invoice.Status == InvoiceStatus.PartiallyPaid))
                    .SumAsync(invoice => invoice.TotalAmount - invoice.PaidAmount, cancellationToken);
            return $"""
                سياق الحساب (طالب — استخدمه فقط لو السؤال عنه. لا تذكر هواتف أو بريد):
                الاسم: {name}
                المجموعات: {groupLine}
                الدرجات: {markLine}
                المتبقي المالي التقريبي: {due:0.##}
                """;
        }

        var studentCount = await TeacherScope.Students(db, tenantContext).CountAsync(cancellationToken);
        var exams = await TeacherScope.Exams(db, tenantContext).AsNoTracking()
            .OrderByDescending(exam => exam.CreatedAt)
            .Select(exam => new { exam.Title, exam.Status })
            .Take(8)
            .ToListAsync(cancellationToken);
        var examLine = exams.Count == 0
            ? "لا توجد امتحانات ظاهرة."
            : string.Join("؛ ", exams.Select(exam => $"{exam.Title} ({exam.Status})"));
        var names = "اختصر. اذكر أسماء فقط لو السؤال طلب كده.";
        if (includeRoster)
        {
            var students = await TeacherScope.Students(db, tenantContext).AsNoTracking()
                .Where(student => student.Status == StudentStatus.Active)
                .OrderBy(student => student.FullName)
                .Select(student => student.FullName)
                .Take(20)
                .ToListAsync(cancellationToken);
            names = students.Count == 0 ? "لا يوجد طلاب ظاهرين." : string.Join("، ", students);
        }

        return $"""
            سياق الحساب (معلم — الأسماء حسب صلاحياتك فقط. لا تذكر هواتف أو بريد):
            عدد الطلاب: {studentCount}
            المجموعات: {groupLine}
            الطلاب: {names}
            الامتحانات: {examLine}
            """;
    }

    public async Task<AiJobResponse> GetJobAsync(Guid id, CancellationToken cancellationToken)
    {
        var job = await ScopedJobs().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("AI_JOB_NOT_FOUND", "AI job not found.");
        return ToResponse(job);
    }

    public async Task<PagedResult<AiJobResponse>> ListJobsAsync(string? cursor, int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 100);
        var page = PageCursor.Decode(cursor);
        var query = ScopedJobs().AsNoTracking();
        if (page is { } p)
        {
            query = query.Where(x => x.CreatedAt < p.CreatedAt || (x.CreatedAt == p.CreatedAt && x.Id.CompareTo(p.Id) < 0));
        }

        var rows = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        var jobsPage = rows.Take(limit).ToList();
        var next = hasMore && jobsPage.Count > 0 ? PageCursor.Encode(jobsPage[^1].CreatedAt, jobsPage[^1].Id) : null;
        return new PagedResult<AiJobResponse>(jobsPage.Select(ToResponse).ToList(), next);
    }

    public async Task<AiJobResponse> ReviewAsync(Guid id, ReviewAiJobRequest request, CancellationToken cancellationToken)
    {
        RequireApprovalPermission();

        var userId = TenantScope.RequireUser(tenantContext);
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var now = clock.UtcNow;
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // A review is a terminal state transition. Serialize reviews per job so
            // only one approval/rejection can create an exam or write audit records.
            await LockAiReviewAsync(tenantId, id, cancellationToken);
            var job = await ScopedJobs().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new DomainException("AI_JOB_NOT_FOUND", "AI job not found.");
            if (job.Status is AiJobStatus.Approved or AiJobStatus.Rejected)
            {
                throw new DomainException("AI_JOB_ALREADY_REVIEWED", "This AI draft has already been reviewed.");
            }
            if (job.Status != AiJobStatus.Completed)
            {
                throw new DomainException("AI_JOB_NOT_READY", "Only a completed AI draft can be reviewed.");
            }

            var input = JsonDocument.Parse(job.InputJson).RootElement;
            var examId = input.TryGetProperty("examId", out var examIdElement) && examIdElement.TryGetGuid(out var linkedExamId)
                ? linkedExamId
                : (Guid?)null;

            if (examId is { } idValue)
            {
                // Share the exam approval lock with ExamService so AI review and
                // direct exam approval cannot race on the same draft.
                await LockExamApprovalAsync(tenantId, idValue, cancellationToken);
            }

            Exam? exam = null;
            if (examId is { } idValueToLoad)
            {
                exam = await db.Exams.SingleOrDefaultAsync(x => x.Id == idValueToLoad, cancellationToken);

                // Direct ExamService approval takes the same exam-approval lock
                // but does not touch the AI job. After waiting for that lock the
                // job snapshot can still say Completed while the exam is already
                // approved. Re-check the locked exam so a second ExamApproved
                // event is never emitted.
                if (exam is not null && exam.Status != ExamStatus.Draft)
                {
                    throw new DomainException("AI_EXAM_ALREADY_APPROVED",
                        "The linked exam has already been approved or archived outside this AI review.");
                }
            }

            if (request.Approve)
            {
                var output = AiExamOutputParser.Parse(job.OutputJson ?? "{}");
                if (exam is null)
                {
                    var groupId = input.GetProperty("groupId").GetGuid();
                    exam = new Exam
                    {
                        TenantId = job.TenantId,
                        GroupId = groupId,
                        Title = output.Title,
                        Instructions = output.Instructions,
                        Source = ExamSource.Ai,
                        AiJobId = job.Id,
                        CreatedByUserId = userId,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    db.Exams.Add(exam);
                }

                // Prefer tracked entities: newly added questions are not visible to a
                // DB query until SaveChanges, so Local must be consulted first.
                var questions = db.ExamQuestions.Local
                    .Where(x => x.ExamId == exam.Id)
                    .ToList();
                if (questions.Count == 0)
                {
                    questions = await db.ExamQuestions.Where(x => x.ExamId == exam.Id).ToListAsync(cancellationToken);
                }

                if (questions.Count == 0)
                {
                    var sortOrder = 1;
                    foreach (var question in output.Questions)
                    {
                        var entity = new ExamQuestion
                        {
                            TenantId = job.TenantId,
                            ExamId = exam.Id,
                            SortOrder = sortOrder++,
                            Text = question.Text,
                            Marks = Money.Round(question.Marks),
                            AnswerKey = question.AnswerKey,
                            CreatedAt = now,
                            UpdatedAt = now
                        };
                        db.ExamQuestions.Add(entity);
                        questions.Add(entity);
                    }

                    if (exam.Status == ExamStatus.Draft)
                    {
                        exam.Title = output.Title;
                        exam.Instructions = output.Instructions;
                        exam.Source = ExamSource.Ai;
                        exam.AiJobId ??= job.Id;
                        exam.UpdatedAt = now;
                    }
                }

                if (questions.Count == 0)
                {
                    throw new DomainException("AI_OUTPUT_INVALID", "The AI draft has no questions to approve.");
                }

                exam.TotalMarks = Money.Round(questions.Sum(x => x.Marks));
                exam.Status = ExamStatus.Approved;
                exam.ApprovedAt = now;
                exam.ApprovedByUserId = userId;
                job.Status = AiJobStatus.Approved;
                job.ApprovedByUserId = userId;
                job.ReviewedAt = now;

                await audit.WriteAsync(job.TenantId, userId, AuditActorType.User, "ai.exam.approved", "AiJob", job.Id,
                    null, new { ExamId = exam.Id, job.Model, job.CostUsd }, null, null, cancellationToken);
                await outbox.EnqueueAsync(job.TenantId, "ExamApproved", "Exam", exam.Id,
                    new { exam.Id, exam.Title, Source = "Ai" }, cancellationToken);
            }
            else
            {
                job.Status = AiJobStatus.Rejected;
                job.ApprovedByUserId = userId;
                job.ReviewedAt = now;
                if (exam is not null && exam.Status == ExamStatus.Draft)
                {
                    exam.Status = ExamStatus.Archived;
                }

                await audit.WriteAsync(job.TenantId, userId, AuditActorType.User, "ai.exam.rejected", "AiJob", job.Id,
                    null, new { request.Notes }, null, null, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(job);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private void RequireApprovalPermission()
    {
        // See ExamService: platform-operator identity never substitutes for the
        // tenant's exams.approve permission.
        if (!tenantContext.HasPermission(PermissionNames.ExamsApprove))
        {
            throw new DomainException("EXAM_APPROVAL_FORBIDDEN", "Teacher approval permission is required to approve an AI-generated exam.");
        }
    }

    private IQueryable<AiJob> ScopedJobs() =>
        db.AiJobs.Where(job => !db.Memberships.Any(m => m.UserId == (tenantContext.UserId ?? Guid.Empty) &&
            m.Role == MembershipRole.Teacher && m.Status == MembershipStatus.Active) ||
            job.GroupId != null && TeacherScope.Groups(db, tenantContext).Any(group => group.Id == job.GroupId));

    private async Task LockAiReviewAsync(Guid tenantId, Guid jobId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
            [$"ai-review:{tenantId:N}:{jobId:N}"],
            cancellationToken);

    private async Task LockExamApprovalAsync(Guid tenantId, Guid examId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
            [$"exam-approval:{tenantId:N}:{examId:N}"],
            cancellationToken);

    private static AiJobResponse ToResponse(AiJob job) =>
        new(job.Id, job.JobType, job.Status.ToString(), job.OutputJson, job.Model,
            job.PromptTokens, job.CompletionTokens, job.CostUsd, job.Error, job.CreatedAt, job.ReviewedAt);
}
