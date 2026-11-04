using EduCore.Api.Infrastructure;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Reporting;
using EduCore.Contracts.Subscriptions;

namespace EduCore.Api.Endpoints;

public static class SubscriptionEndpoints
{
    public static IEndpointRouteBuilder MapSubscriptionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/subscription").WithTags("Subscriptions");

        group.MapGet("/plans", async (ISubscriptionService subscriptions, CancellationToken cancellationToken) =>
                Results.Ok(await subscriptions.ListPlansAsync(cancellationToken)))
            .RequirePermission(PermissionNames.SubscriptionsRead);

        group.MapGet("/", async (ISubscriptionService subscriptions, CancellationToken cancellationToken) =>
            {
                var subscription = await subscriptions.GetAsync(cancellationToken);
                return subscription is null ? Results.NotFound() : Results.Ok(subscription);
            })
            .RequirePermission(PermissionNames.SubscriptionsRead);

        return app;
    }

    public static IEndpointRouteBuilder MapReportingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/reports").WithTags("Reporting");

        group.MapGet("/dashboard", async (IReportingService reports, CancellationToken cancellationToken) =>
                Results.Ok(await reports.GetDashboardAsync(cancellationToken)))
            .RequirePermission(PermissionNames.ReportsRead);

        group.MapGet("/finance/monthly", async (
                int? months,
                IReportingService reports,
                CancellationToken cancellationToken) =>
                Results.Ok(await reports.GetMonthlyFinanceAsync(months ?? 12, cancellationToken)))
            .RequirePermission(PermissionNames.ReportsRead);

        group.MapGet("/payments", async (
                DateOnly? from,
                DateOnly? to,
                IReportingService reports,
                CancellationToken cancellationToken) =>
            {
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                return Results.Ok(await reports.GetPaymentReportAsync(from ?? new DateOnly(today.Year, today.Month, 1),
                    to ?? today, cancellationToken));
            })
            .RequirePermission(PermissionNames.ReportsRead);

        group.MapPost("/payments/export", async (
                DateOnly? from,
                DateOnly? to,
                IReportingService reports,
                CancellationToken cancellationToken) =>
            {
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var job = await reports.QueuePaymentExportAsync(from ?? new DateOnly(today.Year, today.Month, 1),
                    to ?? today, cancellationToken);
                return Results.Accepted($"/api/v1/reports/exports/{job.Id}", job);
            })
            .RequirePermission(PermissionNames.ReportsRead)
            .WithSummary("Queue an audited tenant-scoped payment workbook export.");

        group.MapGet("/exports/{id:guid}", async (
                Guid id,
                IReportingService reports,
                CancellationToken cancellationToken) =>
                Results.Ok(await reports.GetExportAsync(id, cancellationToken, "report.payments.export")))
            .RequirePermission(PermissionNames.ReportsRead)
            .WithSummary("Poll an export job and receive a short-lived private download URL when ready.");

        return app;
    }
}
