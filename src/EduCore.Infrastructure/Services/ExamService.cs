using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using EduCore.Application.Abstractions;
using EduCore.Application.Common;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Exams;
using EduCore.Domain.Academic;
using EduCore.Domain.Common;
using EduCore.Domain.Exams;
using EduCore.Domain.Learning;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRCoder;

namespace EduCore.Infrastructure.Services;

public sealed class ExamService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IOutboxWriter outbox,
    IBackgroundJobQueue jobs,
    IUnitOfWork unitOfWork,
    AiQuotaService quota,
    IOpaqueTokenService tokens,
    IOptions<PlatformOptions> platformOptions,
    IClock clock) : IExamService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ExamResponse> CreateAsync(CreateExamRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            throw new DomainException("INVALID_EXAM_TITLE", "Exam title is required.");
        }

        var group = await TeacherScope.Groups(db, tenantContext).AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == request.GroupId, cancellationToken)
            ?? throw new DomainException("GROUP_NOT_FOUND", "Group not found.");
        if (group.Status != GroupStatus.Active)
        {
            throw new DomainException("GROUP_NOT_ACTIVE", "Exams can only be created for active groups.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            if (request.GenerateFromAi)
            {
                // The prompt fields are checked before the exam or AI job is
                // persisted, so detected identifiers never reach storage or the
                // provider queue.
                // group.Subject is serialized into AiJob.InputJson, so it is
                // part of the provider payload even though the caller did not
                // type it into the prompt fields.
                AiInputPrivacy.EnsureAllowed(request.Title, request.AiPrompt, request.Instructions, group.Subject);
                await quota.EnsureAvailableAsync(cancellationToken);

                var questionCount = request.Questions.Count > 0 ? request.Questions.Count : 10;
                var totalMarks = request.Questions.Count > 0
                    ? request.Questions.Sum(x => x.Marks)
                    : 100m;
                var exam = new Exam
                {
                    TenantId = tenantId,
                    GroupId = group.Id,
                    Title = request.Title.Trim(),
                    Instructions = Clean(request.Instructions),
                    TotalMarks = Money.Round(totalMarks),
                    Status = ExamStatus.Draft,
                    Source = ExamSource.Ai,
                    CreatedByUserId = userId,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.Exams.Add(exam);

                var aiJob = new AiJob
                {
                    TenantId = tenantId,
                    JobType = "ExamGeneration",
                    Status = AiJobStatus.Queued,
                    InputJson = JsonSerializer.Serialize(new
                    {
                        examId = exam.Id,
                        groupId = group.Id,
                        subject = group.Subject ?? request.Title.Trim(),
                        topic = string.IsNullOrWhiteSpace(request.AiPrompt) ? request.Title.Trim() : request.AiPrompt.Trim(),
                        questionCount,
                        totalMarks = exam.TotalMarks,
                        instructions = Clean(request.Instructions)
                    }, JsonOptions),
                    RequestedByUserId = userId,
                    RetentionDeleteAfter = now.AddDays(30),
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.AiJobs.Add(aiJob);
                exam.AiJobId = aiJob.Id;

                await db.SaveChangesAsync(cancellationToken);
                await jobs.EnqueueAsync(tenantId, "ai.exam.generate", new { aiJobId = aiJob.Id },
                    null, $"ai.exam.generate:{aiJob.Id}", cancellationToken);
                await audit.WriteAsync(tenantId, userId, AuditActorType.User, "exam.ai_draft.created", "Exam", exam.Id,
                    null, new { exam.Title, AiJobId = aiJob.Id }, null, null, cancellationToken);
                await outbox.EnqueueAsync(tenantId, "ExamDraftCreated", "Exam", exam.Id, new { exam.Id, exam.Title }, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return ToResponse(exam, []);
            }

            if (request.Questions.Count == 0)
            {
                throw new DomainException("EXAM_QUESTIONS_REQUIRED", "At least one question is required.");
            }

            var questions = request.Questions.Select((x, index) =>
            {
                if (string.IsNullOrWhiteSpace(x.Text))
                {
                    throw new DomainException("INVALID_EXAM_QUESTION", "Question text is required.");
                }
                if (x.Marks <= 0)
                {
                    throw new DomainException("INVALID_EXAM_MARK", "Question marks must be greater than zero.");
                }

                return new ExamQuestion
                {
                    TenantId = tenantId,
                    SortOrder = index + 1,
                    Text = x.Text.Trim(),
                    Marks = Money.Round(x.Marks),
                    AnswerKey = Clean(x.AnswerKey),
                    CreatedAt = now,
                    UpdatedAt = now
                };
            }).ToList();

            var created = new Exam
            {
                TenantId = tenantId,
                GroupId = group.Id,
                Title = request.Title.Trim(),
                Instructions = Clean(request.Instructions),
                TotalMarks = Money.Round(questions.Sum(x => x.Marks)),
                Status = ExamStatus.Draft,
                Source = ExamSource.Manual,
                CreatedByUserId = userId,
                CreatedAt = now,
                UpdatedAt = now
            };
            foreach (var question in questions)
            {
                question.ExamId = created.Id;
            }

            db.Exams.Add(created);
            db.ExamQuestions.AddRange(questions);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "exam.created", "Exam", created.Id,
                null, new { created.Title, created.TotalMarks, Questions = questions.Count }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(created, questions);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<ExamResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var exam = await ScopedExams().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("EXAM_NOT_FOUND", "Exam not found.");
        var questions = await db.ExamQuestions.AsNoTracking()
            .Where(x => x.ExamId == id)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(cancellationToken);
        return ToResponse(exam, questions);
    }

    public async Task<PagedResult<ExamResponse>> ListAsync(string? cursor, int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 100);
        var page = PageCursor.Decode(cursor);
        var query = ScopedExams().AsNoTracking().Where(x => x.Status != ExamStatus.Archived);
        if (page is { } p)
        {
            query = query.Where(x => x.CreatedAt < p.CreatedAt || (x.CreatedAt == p.CreatedAt && x.Id.CompareTo(p.Id) < 0));
        }

        var rows = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(limit + 1).ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        var exams = rows.Take(limit).ToList();
        var ids = exams.Select(x => x.Id).ToList();
        var questions = await db.ExamQuestions.AsNoTracking()
            .Where(x => ids.Contains(x.ExamId))
            .OrderBy(x => x.SortOrder)
            .ToListAsync(cancellationToken);
        var byExam = questions.GroupBy(x => x.ExamId).ToDictionary(x => x.Key, x => x.ToList());
        var next = hasMore && exams.Count > 0 ? PageCursor.Encode(exams[^1].CreatedAt, exams[^1].Id) : null;

        return new PagedResult<ExamResponse>(
            exams.Select(x => ToResponse(x, byExam.GetValueOrDefault(x.Id, []))).ToList(), next);
    }

    public async Task<ExamResponse> ApproveAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireApprovalPermission();
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // Approval is a policy decision reserved to a teacher/owner permission.
            // Serialize concurrent approvals so a draft cannot be approved twice and
            // the audit/outbox records are written exactly once.
            await LockExamApprovalAsync(tenantId, id, cancellationToken);
            var exam = await ScopedExams().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
                ?? throw new DomainException("EXAM_NOT_FOUND", "Exam not found.");
            if (exam.Status != ExamStatus.Draft)
            {
                throw new DomainException("EXAM_NOT_DRAFT", "Only a draft exam can be approved.");
            }

            var questions = await db.ExamQuestions.Where(x => x.ExamId == id).OrderBy(x => x.SortOrder).ToListAsync(cancellationToken);
            if (questions.Count == 0)
            {
                throw new DomainException("EXAM_QUESTIONS_REQUIRED", "An exam cannot be approved without questions.");
            }

            if (exam.Source == ExamSource.Ai)
            {
                var aiJob = await db.AiJobs.SingleOrDefaultAsync(x => x.Id == exam.AiJobId, cancellationToken)
                    ?? throw new DomainException("AI_JOB_NOT_FOUND", "The AI generation job for this exam was not found.");
                if (aiJob.Status is not (AiJobStatus.Completed or AiJobStatus.Approved))
                {
                    throw new DomainException("AI_DRAFT_NOT_READY", "The AI draft is not ready for review.");
                }

                aiJob.Status = AiJobStatus.Approved;
                aiJob.ApprovedByUserId = userId;
                aiJob.ReviewedAt = now;
            }

            exam.TotalMarks = Money.Round(questions.Sum(x => x.Marks));
            exam.Status = ExamStatus.Approved;
            exam.ApprovedAt = now;
            exam.ApprovedByUserId = userId;

            await audit.WriteAsync(exam.TenantId, userId, AuditActorType.User, "exam.approved", "Exam", exam.Id,
                null, new { exam.TotalMarks, Questions = questions.Count }, null, null, cancellationToken);
            await outbox.EnqueueAsync(exam.TenantId, "ExamApproved", "Exam", exam.Id, new { exam.Id, exam.Title }, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(exam, questions);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private void RequireApprovalPermission()
    {
        // Platform-operator status is infrastructure identity, not a tenant
        // approval grant. An operator acting inside a tenant must still hold the
        // tenant's exams.approve permission; otherwise a platform role would
        // silently bypass tenant policy.
        if (!tenantContext.HasPermission(PermissionNames.ExamsApprove))
        {
            throw new DomainException("EXAM_APPROVAL_FORBIDDEN", "Teacher approval permission is required to approve an exam.");
        }
    }

    private async Task LockExamApprovalAsync(Guid tenantId, Guid examId, CancellationToken cancellationToken) =>
        await db.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
            [$"exam-approval:{tenantId:N}:{examId:N}"],
            cancellationToken);

    public async Task<IReadOnlyList<ExamMarkResponse>> GradeAsync(Guid id, GradeExamRequest request, CancellationToken cancellationToken)
    {
        var exam = await ScopedExams().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("EXAM_NOT_FOUND", "Exam not found.");
        if (exam.Status is not (ExamStatus.Approved or ExamStatus.Published))
        {
            throw new DomainException("EXAM_NOT_APPROVED", "Marks can only be recorded for an approved exam.");
        }

        if (request.Marks.Count == 0)
        {
            throw new DomainException("MARKS_REQUIRED", "At least one mark is required.");
        }

        var duplicate = request.Marks.GroupBy(x => x.StudentId).FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null)
        {
            throw new DomainException("DUPLICATE_EXAM_MARK", "Each student may appear only once per grading submission.");
        }

        var studentIds = request.Marks.Select(x => x.StudentId).ToList();
        var enrolled = await db.Enrollments.AsNoTracking()
            .Where(x => x.GroupId == exam.GroupId && studentIds.Contains(x.StudentId) && x.Status == EnrollmentStatus.Active)
            .Select(x => x.StudentId)
            .ToListAsync(cancellationToken);
        if (enrolled.Count != studentIds.Count)
        {
            throw new DomainException("STUDENT_NOT_ENROLLED", "Every graded student must be actively enrolled in the exam group.");
        }

        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            var existing = await db.ExamMarks
                .Where(x => x.ExamId == id && studentIds.Contains(x.StudentId))
                .ToDictionaryAsync(x => x.StudentId, cancellationToken);

            foreach (var entry in request.Marks)
            {
                if (entry.Score < 0 || entry.Score > exam.TotalMarks)
                {
                    throw new DomainException("INVALID_EXAM_SCORE", $"Score must be between 0 and {exam.TotalMarks}.");
                }

                if (existing.TryGetValue(entry.StudentId, out var mark))
                {
                    mark.Score = Money.Round(entry.Score);
                    mark.Notes = Clean(entry.Notes);
                    mark.GradedAt = now;
                    mark.GradedByUserId = userId;
                }
                else
                {
                    db.ExamMarks.Add(new ExamMark
                    {
                        TenantId = exam.TenantId,
                        ExamId = id,
                        StudentId = entry.StudentId,
                        Score = Money.Round(entry.Score),
                        Notes = Clean(entry.Notes),
                        GradedAt = now,
                        GradedByUserId = userId,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(exam.TenantId, userId, AuditActorType.User, "exam.graded", "Exam", exam.Id,
                null, new { Count = request.Marks.Count }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var marks = await db.ExamMarks.AsNoTracking().Where(x => x.ExamId == id).ToListAsync(cancellationToken);
            var names = await db.Students.AsNoTracking()
                .Where(x => studentIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.FullName, cancellationToken);
            return marks.OrderBy(x => names.GetValueOrDefault(x.StudentId, string.Empty))
                .Select(x => new ExamMarkResponse(x.StudentId, names.GetValueOrDefault(x.StudentId, string.Empty), x.Score, x.Notes))
                .ToList();
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<ExamPrintResponse> CreatePrintAssignmentsAsync(Guid id, CancellationToken cancellationToken)
    {
        var exam = await ScopedExams().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("EXAM_NOT_FOUND", "Exam not found.");
        if (exam.Status is not (ExamStatus.Approved or ExamStatus.Published))
        {
            throw new DomainException("EXAM_NOT_APPROVED", "Print assignments require an approved exam.");
        }

        var students = await db.Enrollments.AsNoTracking()
            .Where(x => x.GroupId == exam.GroupId && x.Status == EnrollmentStatus.Active)
            .Join(db.Students.AsNoTracking().Where(x => x.Status == StudentStatus.Active),
                e => e.StudentId, s => s.Id, (_, s) => s)
            .OrderBy(x => x.FullName)
            .ToListAsync(cancellationToken);
        if (students.Count == 0)
        {
            throw new DomainException("NO_STUDENTS_TO_PRINT", "The exam group has no active students.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var batchId = Guid.NewGuid();
        var now = clock.UtcNow;
        var assignments = new List<PrintAssignmentResponse>();
        var baseUrl = platformOptions.Value.PublicApiBaseUrl.TrimEnd('/');

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            // Serialize concurrent rotations so only one batch of tokens remains
            // valid. Without this lock two overlapping requests can both return
            // tokens and the later commit silently invalidates the earlier batch.
            await db.Database.ExecuteSqlRawAsync(
                """
                SELECT 1
                FROM exams.exams
                WHERE id = {0} AND tenant_id = {1}
                FOR UPDATE
                """,
                id, tenantId);

            var existing = await db.ExamPrintAssignments
                .Where(x => x.ExamId == id)
                .ToDictionaryAsync(x => x.StudentId, cancellationToken);

            foreach (var student in students)
            {
                var rawToken = tokens.CreateToken(32);
                if (existing.TryGetValue(student.Id, out var assignment))
                {
                    assignment.TokenHash = tokens.HashToken(rawToken);
                    assignment.PrintedAt = null;
                    assignment.PrintBatchId = batchId;
                    assignment.UpdatedAt = now;
                }
                else
                {
                    db.ExamPrintAssignments.Add(new ExamPrintAssignment
                    {
                        TenantId = tenantId,
                        ExamId = id,
                        StudentId = student.Id,
                        TokenHash = tokens.HashToken(rawToken),
                        PrintBatchId = batchId,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }

                assignments.Add(new PrintAssignmentResponse(
                    student.Id, student.FullName, $"{baseUrl}/api/v1/print/exams/{rawToken}", rawToken));
            }

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "exam.print_assignments.created", "Exam", exam.Id,
                null, new { BatchId = batchId, Count = students.Count }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ExamPrintResponse(exam.Id, assignments);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<PrintableExamResponse> ResolvePrintAsync(string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 200)
        {
            throw new DomainException("PRINT_TOKEN_INVALID", "The print token is invalid.");
        }

        var tokenHash = tokens.HashToken(token);
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.print_lookup', 'true', true)", cancellationToken);
            var assignment = await db.ExamPrintAssignments.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken)
                ?? throw new DomainException("PRINT_TOKEN_INVALID", "The print token is invalid.");
            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.print_lookup', 'false', true)", cancellationToken);
            await db.Database.ExecuteSqlRawAsync(
                "SELECT set_config('app.current_tenant_id', {0}, true)",
                [assignment.TenantId.ToString()], cancellationToken);

            var exam = await db.Exams.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == assignment.ExamId && x.TenantId == assignment.TenantId, cancellationToken)
                ?? throw new DomainException("PRINT_TOKEN_INVALID", "The print token is invalid.");
            var student = await db.Students.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == assignment.StudentId && x.TenantId == assignment.TenantId, cancellationToken)
                ?? throw new DomainException("PRINT_TOKEN_INVALID", "The print token is invalid.");
            var questions = await db.ExamQuestions.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.ExamId == exam.Id && x.TenantId == exam.TenantId)
                .OrderBy(x => x.SortOrder)
                .ToListAsync(cancellationToken);

            var payload = $"{platformOptions.Value.PublicApiBaseUrl.TrimEnd('/')}/api/v1/print/exams/{Uri.EscapeDataString(token)}";
            using var qrGenerator = new QRCodeGenerator();
            using var qrData = qrGenerator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
            var qrCode = new PngByteQRCode(qrData);
            var qrBytes = qrCode.GetGraphic(8);

            var response = new PrintableExamResponse(
                exam.Title,
                exam.Instructions,
                student.FullName,
                questions.Select(x => new ExamQuestionResponse(x.Id, x.SortOrder, x.Text, x.Marks)).ToList(),
                exam.TotalMarks,
                Convert.ToBase64String(qrBytes));
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<byte[]> ExportDocxAsync(Guid id, CancellationToken cancellationToken)
    {
        var exam = await ScopedExams().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new DomainException("EXAM_NOT_FOUND", "Exam not found.");
        if (exam.Status is not (ExamStatus.Approved or ExamStatus.Published))
        {
            throw new DomainException("EXAM_NOT_APPROVED", "Only an approved exam can be exported.");
        }

        var questions = await db.ExamQuestions.AsNoTracking()
            .Where(x => x.ExamId == id)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(cancellationToken);

        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var mainPart = document.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());

            body.AppendChild(Paragraph(exam.Title, bold: true, size: 32));
            body.AppendChild(Paragraph($"Total marks: {exam.TotalMarks:0.##}", size: 22));
            if (!string.IsNullOrWhiteSpace(exam.Instructions))
            {
                body.AppendChild(Paragraph(exam.Instructions, italic: true, size: 22));
            }

            foreach (var question in questions)
            {
                body.AppendChild(Paragraph($"{question.SortOrder}. {question.Text}  ({question.Marks:0.##} marks)", size: 24));
                body.AppendChild(Paragraph("Answer: ____________________________________________________________", size: 22));
                body.AppendChild(Paragraph(string.Empty));
            }

            mainPart.Document.Save();
        }

        return stream.ToArray();
    }

    private static Paragraph Paragraph(string text, bool bold = false, bool italic = false, int size = 22)
    {
        var runProperties = new RunProperties();
        if (bold) runProperties.AppendChild(new Bold());
        if (italic) runProperties.AppendChild(new Italic());
        runProperties.AppendChild(new FontSize { Val = size.ToString() });
        var run = new Run(runProperties);
        run.AppendChild(new Text(text) { Space = SpaceProcessingModeValues.Preserve });
        return new Paragraph(run);
    }

    private static ExamResponse ToResponse(Exam exam, IReadOnlyCollection<ExamQuestion> questions) =>
        new(exam.Id, exam.GroupId, exam.Title, exam.Instructions, exam.TotalMarks, exam.Status.ToString(),
            exam.Source.ToString(), exam.AiJobId, exam.ApprovedAt,
            questions.OrderBy(x => x.SortOrder)
                .Select(x => new ExamQuestionResponse(x.Id, x.SortOrder, x.Text, x.Marks))
                .ToList());

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private IQueryable<Exam> ScopedExams() => TeacherScope.Exams(db, tenantContext);
}
