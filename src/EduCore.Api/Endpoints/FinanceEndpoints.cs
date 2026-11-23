using System.Text;
using EduCore.Api.Infrastructure;
using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Common;
using EduCore.Contracts.Finance;

namespace EduCore.Api.Endpoints;

public static class FinanceEndpoints
{
    public static IEndpointRouteBuilder MapFinanceEndpoints(this IEndpointRouteBuilder app)
    {
        var invoices = app.MapGroup("/api/v1/invoices").WithTags("Finance");

        invoices.MapGet("/", async (
                string? cursor,
                int? limit,
                string? status,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
                Results.Ok(await finance.ListInvoicesAsync(cursor, limit ?? 50, status, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceRead);

        invoices.MapGet("/{id:guid}", async (
                Guid id,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
                Results.Ok(await finance.GetInvoiceAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceRead);

        invoices.MapPost("/", async (
                CreateInvoiceRequest request,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
            {
                var created = await finance.CreateInvoiceAsync(request, cancellationToken);
                return Results.Created($"/api/v1/invoices/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.FinanceWrite);

        invoices.MapPost("/{id:guid}/void", async (
                Guid id,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
                Results.Ok(await finance.VoidInvoiceAsync(id, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceWrite);

        var payments = app.MapGroup("/api/v1/payments").WithTags("Finance");

        payments.MapGet("/", async (
                string? cursor,
                int? limit,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
                Results.Ok(await finance.ListPaymentsAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceRead);

        payments.MapPost("/", async (
                CreatePaymentRequest request,
                HttpContext context,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
            {
                var idempotencyKey = context.Request.Headers["Idempotency-Key"].ToString();
                var created = await finance.CreatePaymentAsync(request, idempotencyKey, cancellationToken);
                return Results.Created($"/api/v1/payments/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.FinanceWrite)
            .WithSummary("Record a cash payment or create an online checkout. Idempotency-Key is required.");

        payments.MapPost("/{id:guid}/reverse", async (
                Guid id,
                ReversePaymentRequest request,
                HttpContext context,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
            {
                var idempotencyKey = context.Request.Headers["Idempotency-Key"].ToString();
                return Results.Ok(await finance.ReversePaymentAsync(id, request, idempotencyKey, cancellationToken));
            })
            .RequirePermission(PermissionNames.FinanceWrite)
            .WithSummary("Reverse a completed payment. Idempotency-Key is required.");

        payments.MapPost("/{id:guid}/receipt", async (
                Guid id,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
            {
                var receipt = await finance.CreateReceiptAsync(id, cancellationToken);
                return Results.Created($"/api/v1/receipts/{receipt.Id}", receipt);
            })
            .RequirePermission(PermissionNames.FinanceWrite);

        payments.MapPost("/attempts/{attemptId:guid}/reconcile", async (
                Guid attemptId,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
                Results.Ok(await finance.ReconcilePaymentAttemptAsync(attemptId, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceWrite)
            .WithSummary("Query the configured payment provider for this tenant's attempt and reconcile only a terminal verified result.");

        app.MapPost("/api/v1/payment-webhooks/{provider}", async (
                string provider,
                HttpContext context,
                IFinanceService finance,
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
                var result = await finance.ProcessWebhookAsync(provider, rawBody, signature, cancellationToken);
                return result.Status == "Rejected"
                    ? Results.Json(new ApiError("WEBHOOK_SIGNATURE_INVALID", "The provider signature could not be verified."),
                        statusCode: StatusCodes.Status400BadRequest)
                    : Results.Ok(result);
            })
            .AllowPublic()
            .RequireRateLimiting("webhook")
            .WithTags("Finance")
            .WithSummary("Receive an idempotent, signature-verified payment provider webhook.");

        var expenses = app.MapGroup("/api/v1/expenses").WithTags("Finance");

        expenses.MapGet("/", async (
                string? cursor,
                int? limit,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
                Results.Ok(await finance.ListExpensesAsync(cursor, limit ?? 50, cancellationToken)))
            .RequirePermission(PermissionNames.FinanceRead);

        expenses.MapPost("/", async (
                CreateExpenseRequest request,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
            {
                var created = await finance.CreateExpenseAsync(request, cancellationToken);
                return Results.Created($"/api/v1/expenses/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.FinanceWrite);

        app.MapPost("/api/v1/reconciliations", async (
                ReconciliationRequest request,
                IFinanceService finance,
                CancellationToken cancellationToken) =>
            {
                var created = await finance.RecordReconciliationAsync(request, cancellationToken);
                return Results.Created($"/api/v1/reconciliations/{created.Id}", created);
            })
            .RequirePermission(PermissionNames.FinanceWrite)
            .WithTags("Finance");

        return app;
    }
}
