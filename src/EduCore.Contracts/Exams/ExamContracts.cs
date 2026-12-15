namespace EduCore.Contracts.Exams;

public sealed record ExamQuestionRequest(
    string Text,
    decimal Marks,
    string? AnswerKey,
    string QuestionType = "short_answer",
    string Difficulty = "medium",
    IReadOnlyList<string>? Options = null);

public sealed record CreateExamRequest(
    Guid GroupId,
    string Title,
    string? Instructions,
    IReadOnlyList<ExamQuestionRequest> Questions,
    bool GenerateFromAi = false,
    string? AiPrompt = null);

public sealed record UpdateExamRequest(
    string Title,
    string? Instructions,
    IReadOnlyList<ExamQuestionRequest> Questions,
    bool Publish = false);

public sealed record ExamQuestionResponse(
    Guid Id,
    int SortOrder,
    string Text,
    decimal Marks,
    string QuestionType = "short_answer",
    string Difficulty = "medium",
    IReadOnlyList<string>? Options = null,
    string? AnswerKey = null);

public sealed record ExamResponse(
    Guid Id,
    Guid GroupId,
    string Title,
    string? Instructions,
    decimal TotalMarks,
    string Status,
    string Source,
    Guid? AiJobId,
    DateTimeOffset? ApprovedAt,
    IReadOnlyList<ExamQuestionResponse> Questions);

public sealed record GradeEntry(Guid StudentId, decimal Score, string? Notes);

public sealed record GradeExamRequest(IReadOnlyList<GradeEntry> Marks);

public sealed record ExamMarkResponse(Guid StudentId, string StudentName, decimal Score, string? Notes);

public sealed record SubmitExamAnswerEntry(Guid QuestionId, string? Answer);

public sealed record SubmitExamRequest(IReadOnlyList<SubmitExamAnswerEntry> Answers);

public sealed record ExamSubmittedAnswerDto(
    Guid QuestionId,
    string QuestionText,
    string QuestionType,
    decimal Marks,
    string? Answer,
    string? CorrectAnswer,
    bool? IsCorrect);

public sealed record ExamSubmissionResponse(
    Guid Id,
    Guid ExamId,
    Guid StudentId,
    string StudentName,
    string StudentCode,
    decimal? AutoScore,
    decimal? FinalScore,
    string Status,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<ExamSubmittedAnswerDto> Answers);

public sealed record PrintExamRequest(Guid GroupId);

public sealed record PrintAssignmentResponse(Guid StudentId, string StudentName, string PrintUrl, string QrToken);

public sealed record ExamPrintResponse(Guid ExamId, IReadOnlyList<PrintAssignmentResponse> Assignments);

public sealed record PrintableExamResponse(
    string ExamTitle,
    string? Instructions,
    string StudentName,
    IReadOnlyList<ExamQuestionResponse> Questions,
    decimal TotalMarks,
    string QrPngBase64);
