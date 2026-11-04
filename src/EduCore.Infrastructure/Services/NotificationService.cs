using EduCore.Application.Abstractions;
using EduCore.Application.Common;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Learning;
using EduCore.Domain.Common;
using EduCore.Domain.Notifications;
using EduCore.Domain.Platform;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed class NotificationService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IBackgroundJobQueue jobs,
    IUnitOfWork unitOfWork,
    ISubscriptionService subscriptions,
    IClock clock) : INotificationService
{
    public async Task<Guid> QueueAsync(QueueNotificationRequest request, CancellationToken cancellationToken)
    {
        await subscriptions.EnsureNewPaidOperationAllowedAsync(cancellationToken);
        var channel = EnumValues.ParseRequired<NotificationChannel>(request.Channel);
        if (string.IsNullOrWhiteSpace(request.Recipient) || request.Recipient.Length > 320)
        {
            throw new DomainException("INVALID_RECIPIENT", "A valid notification recipient is required.");
        }
        if (string.IsNullOrWhiteSpace(request.Template) || request.Template.Length > 120)
        {
            throw new DomainException("INVALID_TEMPLATE", "A notification template is required.");
        }
        if (string.IsNullOrWhiteSpace(request.Body) || request.Body.Length > 8000)
        {
            throw new DomainException("INVALID_NOTIFICATION_BODY", "Notification body is required and must be at most 8000 characters.");
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            if (channel is NotificationChannel.Sms or NotificationChannel.WhatsApp && request.StudentId is null)
            {
                throw new DomainException("COMMUNICATION_CONSENT_REQUIRED", "Student or guardian messages require a student record with recorded channel consent.");
            }
            if (request.StudentId is { } studentId)
            {
                var student = await db.Students.SingleOrDefaultAsync(x => x.Id == studentId, cancellationToken)
                    ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");
                var optedIn = await db.CommunicationPreferences.AnyAsync(x =>
                    x.StudentId == studentId && x.Channel == channel && x.OptIn, cancellationToken);
                if (!optedIn)
                {
                    throw new DomainException("COMMUNICATION_CONSENT_REQUIRED", "The student has not opted in to this communication channel.");
                }

                var allowedRecipient = channel switch
                {
                    NotificationChannel.Email => student.GuardianEmail,
                    NotificationChannel.Sms or NotificationChannel.WhatsApp => student.GuardianPhone,
                    _ => null
                };
                if (string.IsNullOrWhiteSpace(allowedRecipient) ||
                    !string.Equals(NormalizeRecipient(allowedRecipient, channel),
                        NormalizeRecipient(request.Recipient, channel), StringComparison.Ordinal))
                {
                    throw new DomainException("RECIPIENT_MISMATCH", "Student communications must use the guardian contact recorded on the student profile.");
                }
            }

            var notification = new Notification
            {
                TenantId = tenantId,
                StudentId = request.StudentId,
                Channel = channel,
                Recipient = request.Recipient.Trim(),
                Template = request.Template.Trim(),
                Subject = string.IsNullOrWhiteSpace(request.Subject) ? null : request.Subject.Trim(),
                Body = request.Body.Trim(),
                Status = NotificationStatus.Queued,
                CreatedByUserId = userId,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Notifications.Add(notification);
            await db.SaveChangesAsync(cancellationToken);
            await jobs.EnqueueAsync(tenantId, "notification.send", new { notificationId = notification.Id },
                null, $"notification.send:{notification.Id}", cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "notification.queued", "Notification", notification.Id,
                null, new { notification.Channel, notification.Template }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return notification.Id;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<CommunicationPreferenceResponse>> ListPreferencesAsync(Guid studentId, CancellationToken cancellationToken)
    {
        _ = await db.Students.AsNoTracking().SingleOrDefaultAsync(x => x.Id == studentId, cancellationToken)
            ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");
        var preferences = await db.CommunicationPreferences.AsNoTracking()
            .Where(x => x.StudentId == studentId)
            .OrderBy(x => x.Channel)
            .ToListAsync(cancellationToken);
        return preferences.Select(ToResponse).ToList();
    }

    public async Task<CommunicationPreferenceResponse> SetPreferenceAsync(
        Guid studentId,
        SetCommunicationPreferenceRequest request,
        CancellationToken cancellationToken)
    {
        if (studentId == Guid.Empty)
        {
            throw new DomainException("INVALID_STUDENT", "A student ID is required.");
        }
        var channel = EnumValues.ParseRequired<NotificationChannel>(request.Channel);
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var now = clock.UtcNow;

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            _ = await db.Students.SingleOrDefaultAsync(x => x.Id == studentId, cancellationToken)
                ?? throw new DomainException("STUDENT_NOT_FOUND", "Student not found.");
            var preference = await db.CommunicationPreferences.SingleOrDefaultAsync(
                x => x.StudentId == studentId && x.Channel == channel, cancellationToken);
            var wasOptedIn = preference?.OptIn;
            if (preference is null)
            {
                preference = new CommunicationPreference
                {
                    TenantId = tenantId,
                    StudentId = studentId,
                    Channel = channel,
                    OptIn = request.OptIn,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.CommunicationPreferences.Add(preference);
            }
            else
            {
                preference.OptIn = request.OptIn;
                preference.UpdatedAt = now;
            }

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User,
                request.OptIn ? "communication.consent.recorded" : "communication.consent.withdrawn",
                "CommunicationPreference", preference.Id,
                new { optIn = wasOptedIn }, new { preference.Channel, preference.OptIn }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ToResponse(preference);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static CommunicationPreferenceResponse ToResponse(CommunicationPreference preference) =>
        new(preference.StudentId, preference.Channel.ToString(), preference.OptIn, preference.UpdatedAt);

    private static string NormalizeRecipient(string recipient, NotificationChannel channel) =>
        channel == NotificationChannel.Email ? recipient.Trim().ToLowerInvariant() : recipient.Trim();
}
