namespace EduCore.Contracts.Learning;

/// <summary>
/// Queues a teacher AI exam draft on .NET. Interactive student quiz + hint chat
/// are owned by EduCore-AI-Final, not this API.
/// <paramref name="SourceMaterial"/> is required and forwarded S2S so generation is grounded in course text.
/// </summary>
public sealed record CreateAiExamRequest(
    Guid GroupId,
    string Subject,
    string Topic,
    int QuestionCount,
    decimal TotalMarks,
    string? Instructions,
    string? SourceMaterial = null,
    int? EasyCount = null,
    int? MediumCount = null,
    int? HardCount = null,
    IReadOnlyList<string>? QuestionTypes = null,
    bool AllowGeneralKnowledge = true);

public sealed record DraftExamQuestionDto(
    string Text,
    decimal Marks,
    string QuestionType,
    string Difficulty,
    IReadOnlyList<string> Options,
    string? AnswerKey);

public sealed record DraftAiExamResponse(
    string Title,
    string? Instructions,
    bool GroundedInNotes,
    string Model,
    IReadOnlyList<DraftExamQuestionDto> Questions);

public sealed record AiJobResponse(
    Guid Id,
    string JobType,
    string Status,
    string? OutputJson,
    string? Model,
    int PromptTokens,
    int CompletionTokens,
    decimal CostUsd,
    string? Error,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

public sealed record ReviewAiJobRequest(bool Approve, string? Notes);

public sealed record AskAiTurn(string Role, string Content);

public sealed record AttachFileTextRequest(string Text);

public sealed record AskAiRequest(
    string Question,
    string? SourceMaterial = null,
    string? Subject = null,
    IReadOnlyList<AskAiTurn>? History = null,
    Guid? GroupId = null);

public sealed record AskAiResponse(string Answer, string Model);

public sealed record AiStatusResponse(bool Available, string Provider, string? Model, string? Message = null);

public sealed record CreateFileUploadRequest(string FileName, string ContentType, long SizeBytes, Guid? GroupId, bool IsVideo);

public sealed record FileUploadTicketResponse(Guid FileId, string UploadUrl, DateTimeOffset ExpiresAt, string ObjectKey);

public sealed record FileDownloadTicketResponse(string DownloadUrl, DateTimeOffset ExpiresAt);

public sealed record QueueNotificationRequest(
    string Channel,
    string Recipient,
    string Template,
    string Subject,
    string Body,
    Guid? StudentId = null,
    Guid? OperationalSignalId = null);

public sealed record SetCommunicationPreferenceRequest(string Channel, bool OptIn);

public sealed record CommunicationPreferenceResponse(Guid StudentId, string Channel, bool OptIn, DateTimeOffset UpdatedAt);
