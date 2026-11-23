using EduCore.Domain.Common;

namespace EduCore.Domain.Notifications;

public sealed class Notification : TenantEntity
{
    public Guid? StudentId { get; set; }
    public NotificationChannel Channel { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string Template { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string Body { get; set; } = string.Empty;
    public NotificationStatus Status { get; set; } = NotificationStatus.Queued;
    public string? ProviderMessageId { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public Guid? CreatedByUserId { get; set; }
}

public sealed class CommunicationPreference : TenantEntity
{
    public Guid StudentId { get; set; }
    public NotificationChannel Channel { get; set; }
    public bool OptIn { get; set; }
}
