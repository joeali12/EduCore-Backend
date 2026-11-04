using System.Collections.Concurrent;
using System.Text.Json;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Common;
using EduCore.Domain.Common;
using Microsoft.Extensions.Logging;

namespace EduCore.Infrastructure.Providers;

/// <summary>
/// Deterministic local/test payment adapter. It never opens sockets and must only
/// be registered when <c>Providers:Mode</c> is Sandbox and Paymob is not configured.
/// Live mode never selects this type.
/// </summary>
public sealed class FakePaymentProvider(ILogger<FakePaymentProvider> logger) : IPaymentProvider
{
    public const string ProviderName = "FakePayment";
    public const string CheckoutHost = "https://payments.local.test";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<string, OrderState> _orders = new(StringComparer.Ordinal);

    public string Name => ProviderName;
    public bool IsConfigured => true;

    public Task<PaymentCheckoutResult> CreateCheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.Equals(request.CustomerEmail, "fail@educore.test", StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("PAYMENT_PROVIDER_ERROR",
                "The fake payment provider rejected the checkout for the test failure address.");
        }

        var orderId = $"fake-{request.PaymentId:N}";
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(30);
        var state = new OrderState(orderId, request.PaymentId, request.Amount, request.Currency, "Pending", expiresAt);
        _orders[orderId] = state;
        // Merchant/special reference is the payment id so recovery can reconcile by
        // the durable client reference after a crash leaves a pending: placeholder.
        _orders[$"merchant:{request.PaymentId:N}"] = state;

        logger.LogInformation(
            "FAKE PAYMENT: checkout created for payment {PaymentId} order {OrderId}. No remote call was made.",
            request.PaymentId, orderId);

        return Task.FromResult(new PaymentCheckoutResult(
            ProviderName,
            orderId,
            $"{CheckoutHost}/checkout/{orderId}",
            expiresAt));
    }

    public Task<PaymentWebhookResult> VerifyWebhookAsync(string rawBody, string? signature, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return Task.FromResult(Invalid("empty body"));
        }

        FakeWebhookPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<FakeWebhookPayload>(rawBody, JsonOptions);
        }
        catch (JsonException)
        {
            return Task.FromResult(Invalid("malformed json"));
        }

        if (payload is null ||
            string.IsNullOrWhiteSpace(payload.EventId) ||
            string.IsNullOrWhiteSpace(payload.OrderId))
        {
            return Task.FromResult(Invalid("missing event or order id"));
        }

        // Accept a missing signature or the explicit local marker. Never treat a
        // live Paymob HMAC as valid for this adapter.
        if (!string.IsNullOrEmpty(signature) &&
            !string.Equals(signature, "fake", StringComparison.Ordinal))
        {
            return Task.FromResult(Invalid("invalid signature"));
        }

        var kind = ParseKind(payload.Kind);
        if (_orders.TryGetValue(payload.OrderId, out var state))
        {
            state.Status = kind switch
            {
                PaymentEventKind.Refund => "Refunded",
                PaymentEventKind.Void => "Voided",
                _ when payload.Pending => "Pending",
                _ when payload.Success => "Succeeded",
                _ => "Failed"
            };
        }

        var amount = payload.Amount;
        var currency = string.IsNullOrWhiteSpace(payload.Currency) ? Money.Currency : payload.Currency;
        var merchantOrderId = payload.MerchantOrderId
            ?? (_orders.TryGetValue(payload.OrderId, out var known) ? known.PaymentId.ToString("N") : null);

        return Task.FromResult(new PaymentWebhookResult(
            true,
            ProviderName,
            payload.EventId,
            payload.OrderId,
            amount,
            currency,
            payload.Success,
            rawBody,
            payload.Pending,
            kind,
            payload.RefundedAmount,
            kind == PaymentEventKind.Void,
            payload.ParentTransactionId,
            merchantOrderId));
    }

    public Task<ProviderPaymentStatus> GetStatusAsync(string providerOrderId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (providerOrderId.StartsWith("pending:", StringComparison.Ordinal))
        {
            var paymentHex = providerOrderId["pending:".Length..];
            if (_orders.TryGetValue($"merchant:{paymentHex}", out var byMerchant))
            {
                return Task.FromResult(new ProviderPaymentStatus(
                    ProviderName, byMerchant.OrderId, byMerchant.Status, byMerchant.Amount, byMerchant.Currency,
                    byMerchant.PaymentId.ToString("N")));
            }

            return Task.FromResult(new ProviderPaymentStatus(
                ProviderName, providerOrderId, "Pending", 0m, Money.Currency, paymentHex));
        }

        if (_orders.TryGetValue(providerOrderId, out var state))
        {
            return Task.FromResult(new ProviderPaymentStatus(
                ProviderName, state.OrderId, state.Status, state.Amount, state.Currency,
                state.PaymentId.ToString("N")));
        }

        throw new DomainException("PAYMENT_PROVIDER_ORDER_UNKNOWN",
            "The fake payment provider has no record of that order id.");
    }

    private static PaymentWebhookResult Invalid(string reason) =>
        new(false, ProviderName, $"invalid:{reason}", null, 0m, Money.Currency, false, reason);

    private static PaymentEventKind ParseKind(string? kind) =>
        Enum.TryParse<PaymentEventKind>(kind, ignoreCase: true, out var parsed)
            ? parsed
            : PaymentEventKind.Payment;

    private sealed class OrderState(string orderId, Guid paymentId, decimal amount, string currency, string status, DateTimeOffset expiresAt)
    {
        public string OrderId { get; } = orderId;
        public Guid PaymentId { get; } = paymentId;
        public decimal Amount { get; } = amount;
        public string Currency { get; } = currency;
        public string Status { get; set; } = status;
        public DateTimeOffset ExpiresAt { get; } = expiresAt;
    }

    private sealed record FakeWebhookPayload(
        string EventId,
        string OrderId,
        decimal Amount,
        string? Currency,
        bool Success,
        bool Pending = false,
        string? Kind = null,
        decimal RefundedAmount = 0m,
        string? ParentTransactionId = null,
        string? MerchantOrderId = null);
}
