using EduCore.Application.Abstractions.Services;

namespace EduCore.Api.Features.Learning.Controllers;

public sealed class LearningController(
    IAiService ai,
    IFileService files,
    INotificationService notifications)
{
    public IAiService Ai => ai;
    public IFileService Files => files;
    public INotificationService Notifications => notifications;
}
