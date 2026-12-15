using EduCore.Domain.Common;

namespace EduCore.Domain.Exams;

public sealed class Exam : TenantEntity
{
    public Guid GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public decimal TotalMarks { get; set; }
    public ExamStatus Status { get; set; } = ExamStatus.Draft;
    public ExamSource Source { get; set; } = ExamSource.Manual;
    public Guid? AiJobId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
}

public sealed class ExamQuestion : TenantEntity
{
    public Guid ExamId { get; set; }
    public int SortOrder { get; set; }
    public string Text { get; set; } = string.Empty;
    public decimal Marks { get; set; }
    public string QuestionType { get; set; } = "short_answer";
    public string Difficulty { get; set; } = "medium";
    public List<string> Options { get; set; } = [];
    public string? AnswerKey { get; set; }
}

public sealed class ExamSubmission : TenantEntity
{
    public Guid ExamId { get; set; }
    public Guid StudentId { get; set; }
    public string AnswersJson { get; set; } = "[]";
    public decimal? AutoScore { get; set; }
    public decimal? FinalScore { get; set; }
    public string Status { get; set; } = "Submitted";
    public DateTimeOffset SubmittedAt { get; set; }
    public DateTimeOffset? GradedAt { get; set; }
    public Guid? GradedByUserId { get; set; }
    public string? Notes { get; set; }
}

public sealed class ExamMark : TenantEntity
{
    public Guid ExamId { get; set; }
    public Guid StudentId { get; set; }
    public decimal Score { get; set; }
    public Guid GradedByUserId { get; set; }
    public DateTimeOffset GradedAt { get; set; }
    public string? Notes { get; set; }
}

public sealed class ExamPrintAssignment : TenantEntity
{
    public Guid ExamId { get; set; }
    public Guid StudentId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset? PrintedAt { get; set; }
    public Guid? PrintBatchId { get; set; }
}
