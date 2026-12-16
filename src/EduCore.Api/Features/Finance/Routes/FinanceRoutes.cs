using System.Text;
using EduCore.Api.Infrastructure;
using EduCore.Api.Infrastructure.Validation;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Finance;

using EduCore.Api.Features.Finance.Controllers;

namespace EduCore.Api.Features.Finance.Routes;

public static class FinanceRoutes
{
    public static IEndpointRouteBuilder MapFinanceRoutes(this IEndpointRouteBuilder app)
    {
        var invoices = app.MapGroup("/api/v1/invoices").WithTags("Finance").WithFeatureValidation();

        invoices.MapGet("/", async (
                string? cursor,
                int? limit,
                string? status,
                FinanceController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Finance.ListInvoicesAsync(cursor, limit ?? 50, status, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceRead);

        invoices.MapGet("/{id:guid}", async (
                Guid id,
                FinanceController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Finance.GetInvoiceAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceRead);

        invoices.MapPost("/", async (
                CreateInvoiceRequest request,
                FinanceController controller,
                CancellationToken cancellationToken) =>
            {
                var created = await controller.Finance.CreateInvoiceAsync(request, cancellationToken);
                return Results.Created($"/api/v1/invoices/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.FinanceWrite);

        invoices.MapPost("/{id:guid}/void", async (
                Guid id,
                FinanceController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Finance.VoidInvoiceAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceWrite);

        var payments = app.MapGroup("/api/v1/payments").WithTags("Finance").WithFeatureValidation();

        payments.MapGet("/", async (
                string? cursor,
                int? limit,
                FinanceController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Finance.ListPaymentsAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceRead);

        payments.MapPost("/", async (
                CreatePaymentRequest request,
                HttpContext context,
                FinanceController controller,
                CancellationToken cancellationToken) =>
            {
                var idempotencyKey = context.Request.Headers["Idempotency-Key"].ToString();
                var created = await controller.Finance.CreatePaymentAsync(request, idempotencyKey, cancellationToken);
                return Results.Created($"/api/v1/payments/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.FinanceWrite)
            .WithSummary("Record a cash payment or create an online checkout. Idempotency-Key is required.");

        payments.MapPost("/f6-collect", async (
                F6CollectRequest request,
                HttpContext context,
                FinanceController controller,
                CancellationToken cancellationToken) =>
            {
                var idempotencyKey = context.Request.Headers["Idempotency-Key"].ToString();
                var created = await controller.F6.CollectAsync(request, idempotencyKey, cancellationToken);
                return Results.Created($"/api/v1/payments/{created.PaymentId}", created);
            })
            .RequirePermission(PermissionNames.FinanceWrite)
            .WithSummary("F6 monthly collect: invoice + cash payment + optional guardian message (owner/secretary).");

        payments.MapPost("/{id:guid}/reverse", async (
                Guid id,
                ReversePaymentRequest request,
                HttpContext context,
                FinanceController controller,
                CancellationToken cancellationToken) =>
            {
                var idempotencyKey = context.Request.Headers["Idempotency-Key"].ToString();
                return Results.Ok(await controller.Finance.ReversePaymentAsync(id, request, idempotencyKey, cancellationToken));
            })
            .RequirePermission(PermissionNames.FinanceWrite)
            .WithSummary("Reverse a completed payment. Idempotency-Key is required.");

        payments.MapPost("/{id:guid}/receipt", async (
                Guid id,
                FinanceController controller,
                CancellationToken cancellationToken) =>
            {
                var receipt = await controller.Finance.CreateReceiptAsync(id, cancellationToken);
                return Results.Created($"/api/v1/receipts/{receipt.Id}", receipt);
            })
            .RequirePermission(PermissionNames.FinanceWrite);

        payments.MapPost("/attempts/{attemptId:guid}/reconcile", async (
                Guid attemptId,
                FinanceController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Finance.ReconcilePaymentAttemptAsync(attemptId, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceWrite)
            .WithSummary("Query the configured payment provider for this tenant's attempt and reconcile only a terminal verified result.");

        app.MapPost("/api/v1/payment-webhooks/{provider}", async (
                string provider,
                HttpContext context,
                FinanceController controller,
                CancellationToken cancellationToken) =>
            {
                const int maxWebhookBytes = 512 * 1024;
                if (context.Request.ContentLength is > maxWebhookBytes)
                {
                    return Results.Json(new ApiError("INVALID_WEBHOOK", "The webhook payload is empty or too large."),
                        statusCode: StatusCodes.Status413PayloadTooLarge);
                }

                using var buffer = new MemoryStream();
                var chunk = new byte[16 * 1024];
                var total = 0;
                int read;
                while ((read = await context.Request.Body.ReadAsync(chunk, cancellationToken)) > 0)
                {
                    total += read;
                    if (total > maxWebhookBytes)
                    {
                        return Results.Json(new ApiError("INVALID_WEBHOOK", "The webhook payload is empty or too large."),
                            statusCode: StatusCodes.Status413PayloadTooLarge);
                    }
                    buffer.Write(chunk, 0, read);
                }

                var rawBody = Encoding.UTF8.GetString(buffer.ToArray());
                if (string.IsNullOrWhiteSpace(rawBody))
                {
                    return Results.BadRequest(new ApiError("INVALID_WEBHOOK", "The webhook payload is empty or too large."));
                }

                var signature = context.Request.Headers["X-Paymob-Signature"].FirstOrDefault()
                    ?? context.Request.Query["hmac"].FirstOrDefault();
                var result = await controller.Finance.ProcessWebhookAsync(provider, rawBody, signature, cancellationToken);
                return result.Status == "Rejected"
                    ? Results.Json(new ApiError("WEBHOOK_SIGNATURE_INVALID", "The provider signature could not be verified."),
                        statusCode: StatusCodes.Status400BadRequest)
                    : Results.Ok(result);
            })
            .AllowPublic()
            .RequireRateLimiting("webhook")
            .WithTags("Finance").WithFeatureValidation()
            .WithSummary("Receive an idempotent, signature-verified payment provider webhook.");

        var expenses = app.MapGroup("/api/v1/expenses").WithTags("Finance").WithFeatureValidation();

        expenses.MapGet("/", async (
                string? cursor,
                int? limit,
                FinanceController controller,
                CancellationToken cancellationToken) =>
                Results.Ok(await controller.Finance.ListExpensesAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceRead);

        expenses.MapPost("/", async (
                CreateExpenseRequest request,
                FinanceController controller,
                CancellationToken cancellationToken) =>
            {
                var created = await controller.Finance.CreateExpenseAsync(request, cancellationToken);
                return Results.Created($"/api/v1/expenses/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.FinanceWrite);

        app.MapPost("/api/v1/reconciliations", async (
                ReconciliationRequest request,
                FinanceController controller,
                CancellationToken cancellationToken) =>
            {
                var created = await controller.Finance.RecordReconciliationAsync(request, cancellationToken);
                return Results.Created($"/api/v1/reconciliations/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.FinanceWrite)
            .WithTags("Finance").WithFeatureValidation();

        return app;
    }
}
