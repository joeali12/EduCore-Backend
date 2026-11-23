namespace EduCore.Contracts.Exams;

public sealed record ExamQuestionRequest(string Text, decimal Marks, string? AnswerKey);

public sealed record CreateExamRequest(
    Guid GroupId,
    string Title,
    string? Instructions,
    IReadOnlyList<ExamQuestionRequest> Questions,
    bool GenerateFromAi = false,
    string? AiPrompt = null);

public sealed record ExamQuestionResponse(Guid Id, int SortOrder, string Text, decimal Marks);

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
