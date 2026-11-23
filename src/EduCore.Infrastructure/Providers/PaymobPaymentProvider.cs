using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCore.Application.Abstractions.Providers;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Providers;

public sealed class PaymobPaymentProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<ProviderOptions> options,
    ILogger<PaymobPaymentProvider> logger) : IPaymentProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly PaymobOptions _options = options.Value.Paymob;

    public string Name => "Paymob";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.ApiKey) &&
        !string.IsNullOrWhiteSpace(_options.SecretKey) &&
        _options.PaymentMethodIntegrationIds.Length > 0 &&
        _options.PaymentMethodIntegrationIds.All(id => id > 0) &&
        !string.IsNullOrWhiteSpace(_options.HmacSecret) &&
        !string.IsNullOrWhiteSpace(_options.PublicKey) &&
        Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out var baseUri) &&
        baseUri.Scheme == Uri.UriSchemeHttps &&
        Uri.TryCreate(_options.NotificationUrl, UriKind.Absolute, out var callbackUri) &&
        callbackUri.Scheme == Uri.UriSchemeHttps &&
        (string.IsNullOrWhiteSpace(_options.RedirectionUrl) ||
         Uri.TryCreate(_options.RedirectionUrl, UriKind.Absolute, out var redirectUri) && redirectUri.Scheme == Uri.UriSchemeHttps);

    public async Task<PaymentCheckoutResult> CreateCheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        if (string.IsNullOrWhiteSpace(request.CustomerEmail) || string.IsNullOrWhiteSpace(request.CustomerPhone))
        {
            throw new DomainException("PAYMENT_CUSTOMER_CONTACT_REQUIRED",
                "An online payment requires the student's guardian email and phone for the provider.");
        }

        var client = httpClientFactory.CreateClient("paymob");
        var amountCents = ToCents(request.Amount);
        if (amountCents <= 0 || string.IsNullOrWhiteSpace(request.Currency))
        {
            throw new DomainException("PAYMENT_REQUEST_INVALID", "Payment amount and currency must be valid.");
        }

        var nameParts = (request.CustomerName ?? "EduCore Student").Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var payload = new
        {
            amount = amountCents,
            currency = request.Currency.ToUpperInvariant(),
            payment_methods = _options.PaymentMethodIntegrationIds,
            items = new[] { new { name = request.Description, amount = amountCents, description = request.Description, quantity = 1 } },
            billing_data = new
            {
                email = request.CustomerEmail,
                phone_number = request.CustomerPhone,
                first_name = nameParts.ElementAtOrDefault(0) ?? "EduCore",
                last_name = nameParts.ElementAtOrDefault(1) ?? "Student",
                street = "NA", building = "NA", floor = "NA", apartment = "NA",
                city = "NA", country = "EG", state = "NA", postal_code = "NA", shipping_method = "NA"
            },
            customer = new { first_name = nameParts.ElementAtOrDefault(0) ?? "EduCore", last_name = nameParts.ElementAtOrDefault(1) ?? "Student", email = request.CustomerEmail, phone_number = request.CustomerPhone },
            special_reference = request.PaymentId.ToString("N"),
            notification_url = _options.NotificationUrl,
            redirection_url = _options.RedirectionUrl,
            expiration = 3600
        };

        using var message = new HttpRequestMessage(HttpMethod.Post, $"{_options.BaseUrl.TrimEnd('/')}/v1/intention/")
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };
        message.Headers.TryAddWithoutValidation("Authorization", $"Token {_options.SecretKey}");
        using var response = await client.SendAsync(message, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Paymob intention request failed with status {Status}.", (int)response.StatusCode);
            throw new DomainException("PAYMENT_PROVIDER_ERROR", "The payment provider rejected the checkout request.");
        }

        using var intention = JsonDocument.Parse(responseBody);
        var intentionId = GetString(intention.RootElement, "intention_order_id");
        var clientSecret = GetString(intention.RootElement, "client_secret");
        if (string.IsNullOrWhiteSpace(intentionId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            throw new DomainException("PAYMENT_PROVIDER_ERROR", "Paymob did not return the intention id and client secret.");
        }

        var baseUrl = _options.BaseUrl.TrimEnd('/');
        var checkoutUrl = $"{baseUrl}/unifiedcheckout/?publicKey={Uri.EscapeDataString(_options.PublicKey!)}&clientSecret={Uri.EscapeDataString(clientSecret)}";
        logger.LogInformation("Created Paymob intention {OrderId} for payment {PaymentId}.", intentionId, request.PaymentId);
        return new PaymentCheckoutResult(Name, intentionId, checkoutUrl,
            DateTimeOffset.UtcNow.AddHours(1));
    }

    public Task<PaymentWebhookResult> VerifyWebhookAsync(string rawBody, string? signature, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        if (string.IsNullOrWhiteSpace(signature))
        {
            return Task.FromResult(new PaymentWebhookResult(false, Name, string.Empty, null, 0m, string.Empty, false, rawBody));
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(rawBody);
        }
        catch (JsonException)
        {
            return Task.FromResult(new PaymentWebhookResult(false, Name, string.Empty, null, 0m, string.Empty,
                false, rawBody));
        }

        using var ownedDocument = document;
        var root = ownedDocument.RootElement;
        var obj = root.TryGetProperty("obj", out var nested) ? nested : root;
        var expected = ComputeHmac(obj, _options.HmacSecret!);
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expected),
                Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant())))
        {
            return Task.FromResult(new PaymentWebhookResult(false, Name, string.Empty, null, 0m, string.Empty, false, rawBody));
        }

        var transactionId = GetString(obj, "id");
        if (string.IsNullOrWhiteSpace(transactionId))
        {
            return Task.FromResult(new PaymentWebhookResult(false, Name, string.Empty, null, 0m, string.Empty,
                false, rawBody));
        }

        var orderId = obj.TryGetProperty("order", out var order) ? GetString(order, "id") : null;
        var merchantOrderId = order.ValueKind == JsonValueKind.Object ? GetString(order, "merchant_order_id") : null;
        var amountCents = GetDecimal(obj, "amount_cents");
        var currency = GetString(obj, "currency") ?? string.Empty;
        var success = GetBooleanFlag(obj, "success") == true;
        var pending = GetBooleanFlag(obj, "pending") == true;
        var isRefunded = GetBooleanFlag(obj, "is_refunded") == true ||
                         GetBooleanFlag(obj, "is_refund") == true ||
                         GetDecimal(obj, "refunded_amount_cents") > 0;
        var isVoided = GetBooleanFlag(obj, "is_voided") == true ||
                       GetBooleanFlag(obj, "is_void") == true;
        var refundedAmount = GetDecimal(obj, "refunded_amount_cents") / 100m;
        var parentTransactionId = obj.TryGetProperty("parent_transaction", out var parent)
            ? parent.ValueKind == JsonValueKind.Object ? GetString(parent, "id") : GetString(obj, "parent_transaction")
            : null;
        var kind = isVoided
            ? PaymentEventKind.Void
            : isRefunded || refundedAmount > 0
                ? PaymentEventKind.Refund
                : PaymentEventKind.Payment;

        return Task.FromResult(new PaymentWebhookResult(true, Name, transactionId ?? string.Empty, orderId,
            amountCents / 100m, currency, success, rawBody, pending, kind, refundedAmount, isVoided,
            parentTransactionId, merchantOrderId));
    }

    public async Task<ProviderPaymentStatus> GetStatusAsync(string providerOrderId, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var client = httpClientFactory.CreateClient("paymob");
        var authToken = await GetAuthTokenAsync(client, cancellationToken);
        var transaction = await PostAsync<JsonDocument>(client, "/api/ecommerce/orders/transaction_inquiry", new
        {
            auth_token = authToken,
            order_id = providerOrderId,
            merchant_order_id = string.Empty
        }, cancellationToken);
        using var document = transaction ?? throw new DomainException("PAYMENT_PROVIDER_ERROR", "Paymob returned an empty transaction inquiry response.");
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new DomainException("PAYMENT_PROVIDER_ERROR", "Paymob returned an invalid order status payload.");
        }

        var order = root.TryGetProperty("order", out var orderValue) ? orderValue : default;
        var responseOrderId = order.ValueKind == JsonValueKind.Object ? GetString(order, "id") : null;
        var currency = GetString(root, "currency");
        if (string.IsNullOrWhiteSpace(responseOrderId) || string.IsNullOrWhiteSpace(currency))
        {
            // Fail closed rather than echoing the request id and inventing a
            // currency, which would make the downstream identity check
            // tautological.
            throw new DomainException("PAYMENT_PROVIDER_ERROR",
                "Paymob did not return the order id and currency required for reconciliation.");
        }

        var paid = order.ValueKind == JsonValueKind.Object
            ? GetDecimal(order, "paid_amount_cents")
            : 0m;
        if (paid == 0m && GetBooleanFlag(root, "success") == true)
        {
            paid = GetDecimal(root, "amount_cents");
        }
        var refunded = GetDecimal(root, "refunded_amount_cents");
        var success = GetBooleanFlag(root, "success");
        var pending = GetBooleanFlag(root, "pending");
        var isRefunded = GetBooleanFlag(root, "is_refunded") == true ||
                         GetBooleanFlag(root, "is_refund") == true || refunded > 0;
        var isVoided = GetBooleanFlag(root, "is_voided") == true || GetBooleanFlag(root, "is_void") == true;
        var status = isVoided
            ? "voided"
            : isRefunded
                ? paid > 0 && refunded < paid ? "partially_refunded" : "refunded"
                : pending == true
                    ? "pending"
                    : success == false
                        ? "declined"
                        : paid > 0
                            ? "paid"
                            : "pending";

        return new ProviderPaymentStatus(Name, responseOrderId, status, paid / 100m, currency,
            order.ValueKind == JsonValueKind.Object ? GetString(order, "merchant_order_id") : null, refunded / 100m);
    }

    private async Task<string> GetAuthTokenAsync(HttpClient client, CancellationToken cancellationToken)
    {
        var token = await PostAsync<AuthResponse>(client, "/api/auth/tokens",
            new { api_key = _options.ApiKey }, cancellationToken);
        if (token is null || string.IsNullOrWhiteSpace(token.Token))
        {
            throw new DomainException("PAYMENT_PROVIDER_ERROR", "Paymob authentication failed.");
        }

        return token.Token;
    }

    private async Task<T?> PostAsync<T>(HttpClient client, string path, object payload, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync($"{_options.BaseUrl.TrimEnd('/')}{path}", payload, JsonOptions, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Paymob request {Path} failed with status {Status}.", path, (int)response.StatusCode);
            throw new DomainException("PAYMENT_PROVIDER_ERROR", "The payment provider rejected the request.");
        }

        return JsonSerializer.Deserialize<T>(body, JsonOptions);
    }

    private static long ToCents(decimal amount) => checked((long)Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));

    private static string ComputeHmac(JsonElement transaction, string secret)
    {
        var order = transaction.TryGetProperty("order", out var o) ? o : default;
        var source = transaction.TryGetProperty("source_data", out var s) ? s : default;
        var parts = new[]
        {
            GetString(transaction, "amount_cents"),
            GetString(transaction, "created_at"),
            GetString(transaction, "currency"),
            GetBoolean(transaction, "error_occured"),
            GetBoolean(transaction, "has_parent_transaction"),
            GetString(transaction, "id"),
            GetString(transaction, "integration_id"),
            GetBoolean(transaction, "is_3d_secure"),
            GetBoolean(transaction, "is_auth"),
            GetBoolean(transaction, "is_capture"),
            GetBoolean(transaction, "is_refunded"),
            GetBoolean(transaction, "is_standalone_payment"),
            GetBoolean(transaction, "is_voided"),
            order.ValueKind == JsonValueKind.Object ? GetString(order, "id") : string.Empty,
            GetString(transaction, "owner"),
            GetBoolean(transaction, "pending"),
            source.ValueKind == JsonValueKind.Object ? GetString(source, "pan") : string.Empty,
            source.ValueKind == JsonValueKind.Object ? GetString(source, "sub_type") : string.Empty,
            source.ValueKind == JsonValueKind.Object ? GetString(source, "type") : string.Empty,
            GetBoolean(transaction, "success")
        };

        var payload = string.Concat(parts.Select(x => x ?? string.Empty));
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    private static decimal GetDecimal(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            return 0m;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDecimal(out var number) => number,
            JsonValueKind.String when decimal.TryParse(value.GetString(), NumberStyles.Number,
                CultureInfo.InvariantCulture, out var number) => number,
            _ => 0m
        };
    }

    private static bool? GetBooleanFlag(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private static string? GetString(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => string.Empty
        };
    }

    private static string? GetBoolean(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => string.Empty
            }
            : string.Empty;

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new ProviderNotConfiguredException(Name);
        }
    }

    private sealed record AuthResponse(string? Token);
}
