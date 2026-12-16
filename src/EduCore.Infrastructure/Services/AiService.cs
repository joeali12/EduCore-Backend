using System.Text.Json;
using EduCore.Application.Abstractions;
using EduCore.Application.Common;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Learning;
using EduCore.Domain.Academic;
using EduCore.Domain.Attendance;
using EduCore.Domain.Common;
using EduCore.Domain.Exams;
using EduCore.Domain.Finance;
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
                    easyCount = request.EasyCount,
                    mediumCount = request.MediumCount,
                    hardCount = request.HardCount,
                    questionTypes = request.QuestionTypes,
                    allowGeneralKnowledge = request.AllowGeneralKnowledge,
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

    public async Task<DraftAiExamResponse> DraftExamAsync(CreateAiExamRequest request, CancellationToken cancellationToken)
    {
        if (!aiProvider.IsConfigured)
        {
            throw new ProviderNotConfiguredException("AI Service");
        }
        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Topic))
        {
            throw new DomainException("INVALID_AI_REQUEST", "المادة وموضوع الامتحان مطلوبان.");
        }

        var difficultyTotal = (request.EasyCount ?? 0) + (request.MediumCount ?? 0) + (request.HardCount ?? 0);
        var effectiveCount = difficultyTotal > 0 ? Math.Clamp(difficultyTotal, 1, 50) : request.QuestionCount;
        if (effectiveCount is < 1 or > 50)
        {
            throw new DomainException("INVALID_AI_REQUEST", "عدد الأسئلة يجب أن يكون بين 1 و 50.");
        }
        if (request.TotalMarks <= 0)
        {
            throw new DomainException("INVALID_AI_REQUEST", "الدرجة الكلية يجب أن تكون أكبر من صفر.");
        }

        AiInputPrivacy.EnsureAllowed(request.Subject, request.Topic, request.Instructions, request.SourceMaterial);

        var group = await TeacherScope.Groups(db, tenantContext).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == request.GroupId, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "المجموعة غير موجودة.");
        if (group.Status != GroupStatus.Active)
        {
            throw new DomainException("GROUP_NOT_ACTIVE", "يمكن توليد الامتحانات للمجموعات النشطة فقط.");
        }

        var notes = string.IsNullOrWhiteSpace(request.SourceMaterial)
            ? await LoadNoteTextAsync(group.Id, false, cancellationToken)
            : request.SourceMaterial.Trim();

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        await quota.EnsureAvailableAsync(cancellationToken);
        var aiRequest = new AiExamRequest(
            request.Subject.Trim(),
            request.Topic.Trim(),
            effectiveCount,
            request.TotalMarks,
            request.Instructions?.Trim(),
            string.IsNullOrWhiteSpace(notes) ? null : notes,
            request.EasyCount,
            request.MediumCount,
            request.HardCount,
            request.QuestionTypes,
            request.AllowGeneralKnowledge || string.IsNullOrWhiteSpace(notes));

        var result = await aiProvider.GenerateExamAsync(aiRequest, cancellationToken);
        var parsed = AiExamOutputParser.Parse(result.Json);

        var job = new AiJob
        {
            TenantId = tenantId,
            GroupId = group.Id,
            JobType = "ExamDraftDirect",
            Status = AiJobStatus.Completed,
            InputJson = JsonSerializer.Serialize(new
            {
                groupId = group.Id,
                subject = request.Subject.Trim(),
                topic = request.Topic.Trim(),
                questionCount = effectiveCount,
                totalMarks = request.TotalMarks,
                easyCount = request.EasyCount,
                mediumCount = request.MediumCount,
                hardCount = request.HardCount,
                questionTypes = request.QuestionTypes
            }, JsonOptions),
            OutputJson = result.Json,
            Model = result.Model,
            PromptTokens = result.PromptTokens,
            CompletionTokens = result.CompletionTokens,
            CostUsd = result.CostUsd,
            RequestedByUserId = userId,
            RetentionDeleteAfter = now.AddDays(30),
            CreatedAt = now,
            UpdatedAt = now
        };
        db.AiJobs.Add(job);
        await audit.WriteAsync(tenantId, userId, AuditActorType.User, "ai.exam.drafted", "AiJob", job.Id,
            null, new { request.Subject, request.Topic, effectiveCount, parsed.GroundedInNotes }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new DraftAiExamResponse(
            parsed.Title,
            parsed.Instructions,
            parsed.GroundedInNotes || !string.IsNullOrWhiteSpace(notes),
            result.Model,
            parsed.Questions.Select(q => new DraftExamQuestionDto(
                q.Text,
                q.Marks,
                q.QuestionType,
                q.Difficulty,
                q.Options ?? [],
                q.AnswerKey)).ToList());
    }

    public async Task<AskAiResponse> AskAsync(AskAiRequest request, CancellationToken cancellationToken)
    {
        var aiRequest = await PrepareAskRequestAsync(request, cancellationToken);
        var result = await aiProvider.AskAsync(aiRequest, cancellationToken);
        return new AskAiResponse(result.Answer, "Volt IQ");
    }

    public async IAsyncEnumerable<string> AskStreamAsync(
        AskAiRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var aiRequest = await PrepareAskRequestAsync(request, cancellationToken);
        await foreach (var token in aiProvider.AskStreamAsync(aiRequest, cancellationToken))
        {
            yield return token;
        }
    }

    private async Task<AiAskRequest> PrepareAskRequestAsync(AskAiRequest request, CancellationToken cancellationToken)
    {
        if (tenantContext.ActingAsUserId is not null ||
            await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Secretary, cancellationToken) ||
            await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Teacher, cancellationToken))
        {
            throw new DomainException("AI_CHAT_FORBIDDEN", "المساعد التفاعلي Volt IQ متاح فقط لمدير السنتر والمدرس المستقل والطالب.");
        }

        if (!aiProvider.IsConfigured)
        {
            throw new ProviderNotConfiguredException("OpenAI");
        }

        if (string.IsNullOrWhiteSpace(request.Question))
        {
            throw new DomainException("INVALID_AI_REQUEST", "A question is required.");
        }

        AiInputPrivacy.EnsureAllowed(request.Question, request.Subject);
        if (request.GroupId is { } groupId)
        {
            await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, groupId, cancellationToken);
        }

        var isStudent = await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Student, cancellationToken);
        var question = request.Question.Trim();
        var isGreeting = LooksLikeGreetingOrSmallTalk(question);
        var aboutOps = !isGreeting && LooksLikeOperationsQuestion(question);
        var aboutLesson = !isGreeting && LooksLikeLessonQuestion(question);
        var notes = (isGreeting || aboutOps)
            ? ""
            : await LoadNoteTextAsync(request.GroupId, isStudent, cancellationToken);
        var memory = isGreeting || (aboutLesson && !aboutOps)
            ? ""
            : await BuildAccountMemoryAsync(isStudent, aboutOps, cancellationToken);
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(notes))
        {
            parts.Add("مذكرات المجموعة:\n" + (notes.Length > 10_000 ? notes[..10_000] : notes));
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
        if (material.Length > 18_000)
        {
            material = material[..18_000];
        }
        var history = (request.History ?? [])
            .Where(turn => !string.IsNullOrWhiteSpace(turn.Role) && !string.IsNullOrWhiteSpace(turn.Content))
            .TakeLast(4)
            .Select(turn => new AiAskTurn(turn.Role.Trim(), turn.Content.Trim()[..Math.Min(turn.Content.Trim().Length, 350)]))
            .ToList();
        return new AiAskRequest(question, material, request.Subject, history, isStudent ? "student" : "teacher");
    }

    public async Task<AiStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        var status = await aiProvider.GetStatusAsync(cancellationToken);
        return new AiStatusResponse(status.Available, "Volt IQ", status.Available ? "Volt IQ" : null, status.Message);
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

    private static bool LooksLikeGreetingOrSmallTalk(string question)
    {
        if (question.Length > 45 || LooksLikeOperationsQuestion(question) || LooksLikeLessonQuestion(question))
        {
            return false;
        }

        string[] hints =
        [
            "ازيك", "أزيك", "ازي", "عامل ايه", "عامل إيه", "عاملين", "السلام", "اهلا", "أهلا", "هلا",
            "صباح", "مساء", "هاي", "الو", "ألو", "hi", "hello", "فحل", "زابري", "شغال", "موجود",
            "انت مين", "أنت مين", "اخبارك", "أخبارك"
        ];
        return hints.Any(hint => question.Contains(hint, StringComparison.OrdinalIgnoreCase));
    }

    private static bool LooksLikeOperationsQuestion(string question)
    {
        string[] hints =
        [
            "طالب", "طلاب", "عيال", "مستحق", "تحصيل", "فلوس", "دفع", "مدفعش", "مدفعتش", "دفعوش",
            "متبقي", "فاتور", "مجموعة", "مجموعات", "حضور", "غياب", "غاب", "حضر", "درجة", "درجات",
            "امتحان", "ممتحنش", "امتحن", "نتائج", "سكرتير", "ولي", "كام", "عملنا", "دخل",
            "إيراد", "ايراد", "خزنة", "خزنه", "مصروف", "مصاريف", "النهارده", "النهاردة", "الشهر",
            "متأخر", "احصائيات", "إحصائيات", "ملخص", "وضع"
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
            .Select(group => new { group.Id, group.Name, group.Subject })
            .Take(20)
            .ToListAsync(cancellationToken);
        var groupLine = groups.Count == 0
            ? "لا توجد مجموعات."
            : string.Join("؛ ", groups.Select(group =>
                string.IsNullOrWhiteSpace(group.Subject) ? group.Name : $"{group.Name} ({group.Subject})"));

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
                بيانات حقيقية من قاعدة البيانات (طالب — التزم بها حرفياً ولا تذكر هواتف أو بريد):
                الاسم: {name}
                المجموعات: {groupLine}
                الدرجات: {markLine}
                المتبقي المالي: {due:0.##} ج.م
                """;
        }

        var cairoOffset = TimeSpan.FromHours(2);
        var cairoNow = clock.UtcNow.ToOffset(cairoOffset);
        var todayLocalStart = new DateTimeOffset(cairoNow.Year, cairoNow.Month, cairoNow.Day, 0, 0, 0, cairoOffset);
        var todayStartUtc = todayLocalStart.ToUniversalTime();
        var tomorrowStartUtc = todayStartUtc.AddDays(1);
        var monthStartUtc = new DateTimeOffset(cairoNow.Year, cairoNow.Month, 1, 0, 0, 0, cairoOffset).ToUniversalTime();
        var todayDate = DateOnly.FromDateTime(cairoNow.DateTime);
        var monthStartDate = new DateOnly(cairoNow.Year, cairoNow.Month, 1);

        var activeStudents = await TeacherScope.Students(db, tenantContext).AsNoTracking()
            .Where(student => student.Status == StudentStatus.Active)
            .OrderBy(student => student.FullName)
            .Select(student => new { student.Id, student.FullName })
            .ToListAsync(cancellationToken);
        var activeStudentIds = activeStudents.Select(s => s.Id).ToHashSet();

        // Today's and monthly completed payments (tenant-scoped via global query filter)
        var monthPayments = await db.Payments.AsNoTracking()
            .Where(payment =>
                payment.Status == PaymentStatus.Completed &&
                payment.PaidAt != null &&
                payment.PaidAt >= monthStartUtc)
            .Select(payment => new { payment.StudentId, payment.Amount, payment.PaidAt })
            .ToListAsync(cancellationToken);

        var scopedMonthPayments = monthPayments
            .Where(p => activeStudentIds.Count == 0 || activeStudentIds.Contains(p.StudentId))
            .ToList();
        var todayPayments = scopedMonthPayments
            .Where(p => p.PaidAt >= todayStartUtc && p.PaidAt < tomorrowStartUtc)
            .ToList();
        var todayCollected = todayPayments.Sum(p => p.Amount);
        var monthCollected = scopedMonthPayments.Sum(p => p.Amount);
        var paidThisMonthIds = scopedMonthPayments.Select(p => p.StudentId).ToHashSet();

        // Expenses today and this month
        var monthExpenseRows = await db.Expenses.AsNoTracking()
            .Where(expense => expense.Status != ExpenseStatus.Reversed && expense.ExpenseDate >= monthStartDate)
            .Select(expense => new { expense.ExpenseDate, expense.Amount })
            .ToListAsync(cancellationToken);
        var todayExpenses = monthExpenseRows.Where(e => e.ExpenseDate == todayDate).Sum(e => e.Amount);
        var monthExpenses = monthExpenseRows.Sum(e => e.Amount);

        // Open unpaid/partially paid invoices joined to visible students
        var openInvoiceRows = await (
            from invoice in db.Invoices.AsNoTracking()
            join student in TeacherScope.Students(db, tenantContext).AsNoTracking() on invoice.StudentId equals student.Id
            where invoice.StudentId != null &&
                  (invoice.Status == InvoiceStatus.Issued || invoice.Status == InvoiceStatus.PartiallyPaid) &&
                  invoice.TotalAmount > invoice.PaidAmount
            select new
            {
                student.Id,
                student.FullName,
                Remaining = invoice.TotalAmount - invoice.PaidAmount
            }
        ).ToListAsync(cancellationToken);

        var openBalances = openInvoiceRows
            .GroupBy(row => new { row.Id, row.FullName })
            .Select(g => new { g.Key.Id, g.Key.FullName, Remaining = g.Sum(x => x.Remaining) })
            .OrderByDescending(x => x.Remaining)
            .ToList();
        var totalOutstanding = openBalances.Sum(x => x.Remaining);
        var unpaidInvoiceLine = openBalances.Count == 0
            ? "لا يوجد طلاب عليهم فواتير متأخرة (0 ج.م)"
            : string.Join("، ", openBalances.Take(15).Select(x => $"{x.FullName} (متبقي {x.Remaining:0.##} ج.م)"));

        var noPaymentThisMonth = activeStudents
            .Where(s => !paidThisMonthIds.Contains(s.Id))
            .Select(s => s.FullName)
            .ToList();
        var noPaymentLine = noPaymentThisMonth.Count == 0
            ? "كل الطلاب سددوا دفعات هذا الشهر"
            : string.Join("، ", noPaymentThisMonth.Take(15)) +
              (noPaymentThisMonth.Count > 15 ? $" (وآخرون: {noPaymentThisMonth.Count - 15})" : "");

        // Exam submission status for up to 2 latest approved/published exams
        var publishedExams = await TeacherScope.Exams(db, tenantContext).AsNoTracking()
            .Where(exam => exam.Status == ExamStatus.Approved || exam.Status == ExamStatus.Published)
            .OrderByDescending(exam => exam.CreatedAt)
            .Select(exam => new { exam.Id, exam.Title, exam.GroupId, exam.Status })
            .Take(2)
            .ToListAsync(cancellationToken);

        var examStatusLines = new List<string>();
        if (publishedExams.Count > 0)
        {
            var examIds = publishedExams.Select(e => e.Id).ToList();
            var examGroupIds = publishedExams.Select(e => e.GroupId).Distinct().ToList();

            var enrolledByGroup = await (
                from enrollment in db.Enrollments.AsNoTracking()
                join student in TeacherScope.Students(db, tenantContext).AsNoTracking() on enrollment.StudentId equals student.Id
                where examGroupIds.Contains(enrollment.GroupId) &&
                      enrollment.Status == EnrollmentStatus.Active &&
                      student.Status == StudentStatus.Active
                select new { enrollment.GroupId, student.Id, student.FullName }
            ).ToListAsync(cancellationToken);

            var submissionRows = await db.ExamSubmissions.AsNoTracking()
                .Where(sub => examIds.Contains(sub.ExamId))
                .Select(sub => new { sub.ExamId, sub.StudentId })
                .ToListAsync(cancellationToken);
            var markRows = await db.ExamMarks.AsNoTracking()
                .Where(mark => examIds.Contains(mark.ExamId))
                .Select(mark => new { mark.ExamId, mark.StudentId })
                .ToListAsync(cancellationToken);

            foreach (var exam in publishedExams)
            {
                var enrolled = enrolledByGroup
                    .Where(e => e.GroupId == exam.GroupId)
                    .DistinctBy(e => e.Id)
                    .ToList();
                var doneIds = submissionRows.Where(s => s.ExamId == exam.Id).Select(s => s.StudentId)
                    .Concat(markRows.Where(m => m.ExamId == exam.Id).Select(m => m.StudentId))
                    .ToHashSet();

                if (enrolled.Count == 0)
                {
                    examStatusLines.Add($"{exam.Title}: لا يوجد طلاب مسجلون في المجموعة");
                    continue;
                }

                var missing = enrolled.Where(e => !doneIds.Contains(e.Id)).Select(e => e.FullName).ToList();
                var submittedCount = enrolled.Count - missing.Count;
                var missingText = missing.Count == 0
                    ? "الكل امتحن"
                    : string.Join("، ", missing.Take(12)) + (missing.Count > 12 ? $" (+{missing.Count - 12})" : "");
                examStatusLines.Add($"{exam.Title}: امتحن {submittedCount}/{enrolled.Count} | لم يمتحنوا ({missing.Count}): {missingText}");
            }
        }
        else
        {
            var draftCount = await TeacherScope.Exams(db, tenantContext).CountAsync(cancellationToken);
            examStatusLines.Add(draftCount == 0
                ? "لا توجد امتحانات مسجلة."
                : $"لا توجد امتحانات منشورة أو معتمدة حالياً (عدد المسودات: {draftCount}).");
        }

        // Today's attendance
        var todayAttendance = await db.AttendanceRecords.AsNoTracking()
            .Where(record => record.RecordedAt >= todayStartUtc && record.RecordedAt < tomorrowStartUtc)
            .Select(record => record.Status)
            .ToListAsync(cancellationToken);
        var presentCount = todayAttendance.Count(s => s == AttendanceStatus.Present);
        var lateCount = todayAttendance.Count(s => s == AttendanceStatus.Late);
        var absentCount = todayAttendance.Count(s => s == AttendanceStatus.Absent);

        var rosterLine = includeRoster
            ? (activeStudents.Count == 0
                ? "لا يوجد طلاب نشطون."
                : string.Join("، ", activeStudents.Take(20).Select(s => s.FullName)))
            : "مختصر";

        return $"""
            بيانات حقيقية من قاعدة البيانات (التزم بها حرفياً ولا تخترع أي رقم أو اسم، ولا تذكر هواتف أو بريد):
            - عدد الطلاب النشطين: {activeStudents.Count}
            - المجموعات ({groups.Count}): {groupLine}
            - تحصيل اليوم: {todayCollected:0.##} ج.م ({todayPayments.Count} دفعة)
            - تحصيل الشهر: {monthCollected:0.##} ج.م ({scopedMonthPayments.Count} دفعة)
            - المصروفات: اليوم {todayExpenses:0.##} ج.م | الشهر {monthExpenses:0.##} ج.م
            - فواتير غير مسددة (إجمالي {totalOutstanding:0.##} ج.م): {unpaidInvoiceLine}
            - طلاب بدون دفعات هذا الشهر ({noPaymentThisMonth.Count}): {noPaymentLine}
            - الامتحانات: {string.Join(" || ", examStatusLines)}
            - حضور اليوم: {presentCount} حاضر، {lateCount} متأخر، {absentCount} غائب
            - أسماء الطلاب: {rosterLine}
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
                            QuestionType = question.QuestionType,
                            Difficulty = question.Difficulty,
                            Options = question.Options?.ToList() ?? [],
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
