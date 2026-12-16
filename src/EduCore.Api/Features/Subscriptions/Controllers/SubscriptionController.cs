using EduCore.Application.Abstractions.Services;

namespace EduCore.Api.Features.Subscriptions.Controllers;

public sealed class SubscriptionController(
    ISubscriptionService subscriptions,
    IReportingService reports)
{
    public ISubscriptionService Subscriptions => subscriptions;
    public IReportingService Reports => reports;
}
