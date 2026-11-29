namespace EduCore.Contracts.Learning;

public sealed record CreateAiExamRequest(Guid GroupId, string Subject, string Topic, int QuestionCount, decimal TotalMarks, string? Instructions);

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
