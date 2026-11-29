using EduCore.Api.Infrastructure;
using EduCore.Api.Infrastructure.Validation;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Reporting;
using EduCore.Contracts.Subscriptions;

using EduCore.Api.Features.Subscriptions.Controllers;

namespace EduCore.Api.Features.Subscriptions.Routes;

public static class SubscriptionRoutes
{
    public static IEndpointRouteBuilder MapSubscriptionRoutes(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/subscription").WithTags("Subscriptions").WithFeatureValidation();

        group.MapGet("/plans", async (SubscriptionController controller, CancellationToken cancellationToken) =>
                Results.Ok(await controller.Subscriptions.ListPlansAsync(cancellationToken)))
            .RequirePermission(PermissionNames.SubscriptionsRead);

        group.MapGet("/", async (SubscriptionController controller, CancellationToken cancellationToken) =>
            {
                var subscription = await controller.Subscriptions.GetAsync(cancellationToken);
                return subscription is null ? Results.NotFound() : Results.Ok(subscription);
            })
            .RequirePermission(PermissionNames.SubscriptionsRead);

        return app;
    }

    public static IEndpointRouteBuilder MapReportingRoutes(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/reports").WithTags("Reporting").WithFeatureValidation();

        group.MapGet("/dashboard", async (SubscriptionController controller, CancellationToken cancellationToken) =>
                Results.Ok(await controller.Reports.GetDashboardAsync(cancellationToken)))
            .RequirePermission(PermissionNames.ReportsRead);

        group.MapGet("/finance/monthly", async (
                int? months,
                SubscriptionController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Reports.GetMonthlyFinanceAsync(months ?? 12, cancellationToken)))
            .RequirePermission(PermissionNames.ReportsRead);

        group.MapGet("/payments", async (
                DateOnly? from,
                DateOnly? to,
                SubscriptionController controller,
                CancellationToken cancellationToken) =>
            {
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                return Results.Ok(await controller.Reports.GetPaymentReportAsync(from ?? new DateOnly(today.Year, today.Month, 1),
                    to ?? today, cancellationToken));
            })
            .RequirePermission(PermissionNames.ReportsRead);

        group.MapPost("/payments/export", async (
                DateOnly? from,
                DateOnly? to,
                SubscriptionController controller,
                CancellationToken cancellationToken) =>
            {
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var job = await controller.Reports.QueuePaymentExportAsync(from ?? new DateOnly(today.Year, today.Month, 1),
                    to ?? today, cancellationToken);
                return Results.Accepted($"/api/v1/reports/exports/{job.Id}", job);
            })
            .RequirePermission(PermissionNames.ReportsRead)
            .WithSummary("Queue an audited tenant-scoped payment workbook export.");

        group.MapGet("/exports/{id:guid}", async (
                Guid id,
                SubscriptionController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Reports.GetExportAsync(id, cancellationToken, "report.payments.export")))
            .RequirePermission(PermissionNames.ReportsRead)
            .WithSummary("Poll an export job and receive a short-lived private download URL when ready.");

        return app;
    }
}
