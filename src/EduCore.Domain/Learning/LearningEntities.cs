using EduCore.Domain.Common;

namespace EduCore.Domain.Learning;

public sealed class AiJob : TenantEntity
{
    public Guid? GroupId { get; set; }
    public string JobType { get; set; } = "ExamGeneration";
    public AiJobStatus Status { get; set; } = AiJobStatus.Queued;
    public string InputJson { get; set; } = "{}";
    public string? OutputJson { get; set; }
    public string? Model { get; set; }
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public decimal CostUsd { get; set; }
    public Guid RequestedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset RetentionDeleteAfter { get; set; }
    public string? Error { get; set; }
}

public sealed class FileObject : TenantEntity
{
    public string Bucket { get; set; } = string.Empty;
    public string ObjectKey { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeBytes { get; set; }
    public string? Checksum { get; set; }
    public FileStatus Status { get; set; } = FileStatus.Pending;
    public Guid CreatedByUserId { get; set; }
    public Guid? GroupId { get; set; }
    public string? ExtractedText { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

public sealed class VideoAsset : TenantEntity
{
    public Guid FileObjectId { get; set; }
    public Guid? GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int? DurationSeconds { get; set; }
    public VideoStatus Status { get; set; } = VideoStatus.Pending;
    public Guid CreatedByUserId { get; set; }
}
