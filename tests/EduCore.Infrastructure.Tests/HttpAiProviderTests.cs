using System.Net;
using System.Text;
using System.Text.Json;
using EduCore.Application.Abstractions.Providers;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Providers;
using Microsoft.Extensions.Options;
using Xunit;

namespace EduCore.Infrastructure.Tests;

public sealed class HttpAiProviderTests
{
    [Fact]
    public async Task GenerateExamAsync_maps_success_payload()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new
                {
                    json = "{\"questions\":[]}",
                    model = "demo-model",
                    promptTokens = 11,
                    completionTokens = 22,
                    costUsd = 0.01m
                }),
                Encoding.UTF8,
                "application/json")
        });

        var provider = CreateProvider(handler, enabled: true, apiKey: "secret");
        var result = await provider.GenerateExamAsync(
            new AiExamRequest("Math", "Algebra", 3, 10, null, "Unit fractions excerpt"),
            CancellationToken.None);

        Assert.Equal("demo-model", result.Model);
        Assert.Equal(11, result.PromptTokens);
        Assert.Equal(22, result.CompletionTokens);
        Assert.Contains("questions", result.Json, StringComparison.Ordinal);
        Assert.Equal("secret", handler.LastApiKey);
        Assert.Equal("/api/ai/exams/generate", handler.LastPath);
        Assert.Contains("sourceMaterial", handler.LastBody ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("Unit fractions excerpt", handler.LastBody ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GenerateExamAsync_maps_error_code_without_leaking_body()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent(
                """{"error_code":"AI_SERVICE_ERROR","message":"provider down","secret":"do-not-leak"}""",
                Encoding.UTF8,
                "application/json")
        });

        var provider = CreateProvider(handler, enabled: true, apiKey: "secret");
        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            provider.GenerateExamAsync(new AiExamRequest("Math", "Algebra", 3, 10, null), CancellationToken.None));

        Assert.Equal("AI_SERVICE_ERROR", ex.Code);
        Assert.Equal("provider down", ex.Message);
        Assert.DoesNotContain("do-not-leak", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GenerateExamAsync_requires_configuration()
    {
        var provider = CreateProvider(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)), enabled: false, apiKey: null);
        await Assert.ThrowsAsync<ProviderNotConfiguredException>(() =>
            provider.GenerateExamAsync(new AiExamRequest("Math", "Algebra", 3, 10, null), CancellationToken.None));
    }

    private static HttpAiProvider CreateProvider(StubHandler handler, bool enabled, string? apiKey)
    {
        var factory = new StubHttpClientFactory(handler);
        var options = Microsoft.Extensions.Options.Options.Create(new AiServiceOptions
        {
            Enabled = enabled,
            BaseUrl = "http://localhost:8000",
            TimeoutSeconds = 30,
            InternalApiKey = apiKey
        });
        return new HttpAiProvider(factory, options);
    }

    private sealed class StubHttpClientFactory(StubHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:8000/") };
            return client;
        }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public string? LastApiKey { get; private set; }
        public string? LastPath { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastPath = request.RequestUri?.PathAndQuery;
            if (request.Headers.TryGetValues("X-Internal-API-Key", out var values))
            {
                LastApiKey = values.FirstOrDefault();
            }

            if (request.Content is not null)
            {
                LastBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return responder(request);
        }
    }
}
