using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EduCore.Application.Abstractions.Providers;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Providers;

public sealed class OpenAiProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<ProviderOptions> options) : IAiProvider
{
    private readonly OpenAiOptions _options = options.Value.OpenAi;

    public string Name => "OpenAI";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey) && !string.IsNullOrWhiteSpace(_options.Model);

    public async Task<AiExamResult> GenerateExamAsync(AiExamRequest request, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new ProviderNotConfiguredException(Name);
        }

        var client = httpClientFactory.CreateClient("openai");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 10, 180)));

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, BuildEndpoint());
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        if (!string.IsNullOrWhiteSpace(_options.Organization))
        {
            httpRequest.Headers.Add("OpenAI-Organization", _options.Organization);
        }

        httpRequest.Content = JsonContent.Create(new
        {
            model = _options.Model,
            messages = new object[]
            {
                new
                {
                    role = "system",
                    content = "You author draft school exams. Return only a JSON object. Never include student names, email addresses, phone numbers, or other personal data."
                },
                new
                {
                    role = "user",
                    content = BuildPrompt(request)
                }
            },
            response_format = new { type = "json_object" },
            max_completion_tokens = 6000
        });

        using var response = await client.SendAsync(httpRequest, timeout.Token);
        var body = await response.Content.ReadAsStringAsync(timeout.Token);
        if (!response.IsSuccessStatusCode)
        {
            throw new DomainException("AI_PROVIDER_ERROR", "The AI provider rejected the draft request.");
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var content = root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()
            ?? throw new DomainException("AI_PROVIDER_ERROR", "The AI provider returned no content.");
        var promptTokens = root.TryGetProperty("usage", out var usage) && usage.TryGetProperty("prompt_tokens", out var p)
            ? p.GetInt32()
            : 0;
        var completionTokens = usage.TryGetProperty("completion_tokens", out var c) ? c.GetInt32() : 0;
        var cost = promptTokens / 1_000_000m * _options.InputCostPerMillionUsd +
                   completionTokens / 1_000_000m * _options.OutputCostPerMillionUsd;

        return new AiExamResult(content, _options.Model, promptTokens, completionTokens, decimal.Round(cost, 6));
    }

    public Task<AiAskResult> AskAsync(AiAskRequest request, CancellationToken cancellationToken) =>
        throw new DomainException("AI_CHAT_UNAVAILABLE", "Grounded chat requires the local AI service.");

    private string BuildEndpoint()
    {
        var baseUrl = _options.BaseUrl.TrimEnd('/');
        return baseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)
            ? $"{baseUrl}/chat/completions"
            : $"{baseUrl}/v1/chat/completions";
    }

    private static string BuildPrompt(AiExamRequest request)
    {
        var material = string.IsNullOrWhiteSpace(request.SourceMaterial)
            ? "None"
            : request.SourceMaterial.Trim();
        return $$"""
        Create a draft exam.
        Subject: {{request.Subject}}
        Topic: {{request.Topic}}
        Question count: {{request.QuestionCount}}
        Total marks: {{request.TotalMarks:0.##}}
        Additional instructions: {{request.Instructions ?? "None"}}
        Source material (ground the questions on this when present): {{material}}

        Return JSON with this exact shape:
        {"title":"...","instructions":"...","questions":[{"text":"...","marks":1,"answerKey":"..."}]}

        The marks must sum to the requested total marks. Do not include any student data.
        """;
    }
}
