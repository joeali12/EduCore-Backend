using System.Net;
using System.Text.Json;
using EduCore.Application.Abstractions.Providers;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Providers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduCore.Infrastructure.Tests;

public sealed class PaymobIntentionTests
{
    [Fact]
    public async Task Checkout_uses_intention_api_with_all_selected_integration_ids()
    {
        HttpRequestMessage? sent = null;
        string? body = null;
        var handler = new CallbackHandler(async (request, cancellationToken) =>
        {
            sent = request;
            body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("{\"intention_order_id\":\"ord-123\",\"client_secret\":\"secret/client?x\"}")
            };
        });
        var provider = CreateProvider(handler);

        var result = await provider.CreateCheckoutAsync(new PaymentCheckoutRequest(
            Guid.NewGuid(), Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"), 125.50m, "EGP",
            "Monthly tuition", "Test Guardian", "guardian@example.invalid", "+201000000000"), CancellationToken.None);

        Assert.Equal("POST", sent!.Method.Method);
        Assert.Equal("https://accept.paymob.com/v1/intention/", sent.RequestUri!.AbsoluteUri);
        Assert.Equal("Token test-secret", sent.Headers.Authorization!.ToString());
        using var json = JsonDocument.Parse(body!);
        var root = json.RootElement;
        Assert.Equal(12550, root.GetProperty("amount").GetInt32());
        Assert.Equal(new[] { 111, 222 }, root.GetProperty("payment_methods").EnumerateArray().Select(x => x.GetInt32()));
        Assert.Equal("aaaaaaaabbbbccccddddeeeeeeeeeeee", root.GetProperty("special_reference").GetString());
        Assert.Equal("guardian@example.invalid", root.GetProperty("billing_data").GetProperty("email").GetString());
        Assert.Equal("ord-123", result.ProviderOrderId);
        Assert.Contains("publicKey=test-public", result.CheckoutUrl);
        Assert.Contains("clientSecret=secret%2Fclient%3Fx", result.CheckoutUrl);
    }

    [Fact]
    public async Task Checkout_fails_closed_when_provider_does_not_return_checkout_secrets()
    {
        var provider = CreateProvider(new CallbackHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"intention_order_id\":\"ord-123\"}")
        })));

        var error = await Assert.ThrowsAsync<EduCore.Domain.Common.DomainException>(() => provider.CreateCheckoutAsync(
            new PaymentCheckoutRequest(Guid.NewGuid(), Guid.NewGuid(), 10m, "EGP", "Tuition", "Test", "a@example.invalid", "+201000000000"),
            CancellationToken.None));
        Assert.Equal("PAYMENT_PROVIDER_ERROR", error.Code);
    }

    [Fact]
    public async Task Status_uses_transaction_inquiry_and_returns_order_identity()
    {
        var calls = 0;
        var handler = new CallbackHandler(async (request, cancellationToken) =>
        {
            calls++;
            if (calls == 1)
            {
                Assert.EndsWith("/api/auth/tokens", request.RequestUri!.AbsoluteUri);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"token\":\"inquiry-token\"}")
                };
            }

            Assert.Equal("POST", request.Method.Method);
            Assert.EndsWith("/api/ecommerce/orders/transaction_inquiry", request.RequestUri!.AbsoluteUri);
            using var requestBody = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.Equal("456", requestBody.RootElement.GetProperty("order_id").GetString());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":77,"pending":false,"amount_cents":12550,"success":true,"is_voided":false,"is_refunded":false,"refunded_amount_cents":0,"currency":"EGP","order":{"id":456,"paid_amount_cents":12550,"merchant_order_id":"aaaaaaaabbbbccccddddeeeeeeeeeeee"}}""")
            };
        });
        var provider = CreateProvider(handler);

        var status = await provider.GetStatusAsync("456", CancellationToken.None);

        Assert.Equal(2, calls);
        Assert.Equal("456", status.ProviderOrderId);
        Assert.Equal("paid", status.Status);
        Assert.Equal(125.50m, status.Amount);
        Assert.Equal("EGP", status.Currency);
        Assert.Equal("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee".Replace("-", string.Empty), status.MerchantOrderId);
    }

    private static PaymobPaymentProvider CreateProvider(HttpMessageHandler handler)
    {
        var options = Microsoft.Extensions.Options.Options.Create(new ProviderOptions
        {
            Paymob = new PaymobOptions
            {
                BaseUrl = "https://accept.paymob.com",
                ApiKey = "legacy-inquiry-key",
                SecretKey = "test-secret",
                PublicKey = "test-public",
                PaymentMethodIntegrationIds = [111, 222],
                HmacSecret = "test-hmac",
                NotificationUrl = "https://staging.example.invalid/api/v1/payment-webhooks/paymob",
                Sandbox = true
            }
        });
        var clients = new TestHttpClientFactory(handler);
        return new PaymobPaymentProvider(clients, options, NullLogger<PaymobPaymentProvider>.Instance);
    }

    private sealed class TestHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class CallbackHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            callback(request, cancellationToken);
    }
}
