using System.Net.Http.Json;
using System.Text.Json;
using EduCore.Application.Abstractions.Providers;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Providers;

public sealed class HttpAiProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<AiServiceOptions> options) : IAiProvider
{
    private readonly AiServiceOptions _options = options.Value;

    public string Name => "AI Service";
    public bool IsConfigured => _options.Enabled && !string.IsNullOrWhiteSpace(_options.BaseUrl);

    public async Task<AiExamResult> GenerateExamAsync(AiExamRequest request, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new ProviderNotConfiguredException(Name);
        }

        var client = httpClientFactory.CreateClient("ai-service");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 10, 300)));

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/ai/exams/generate");
        if (!string.IsNullOrWhiteSpace(_options.InternalApiKey))
        {
            httpRequest.Headers.Add("X-Internal-API-Key", _options.InternalApiKey);
        }
        // S2S exam-draft only. Student quiz + hint chat live on AI-Final
        // (not proxied through this provider).
        httpRequest.Content = JsonContent.Create(new
        {
            subject = request.Subject,
            topic = request.Topic,
            questionCount = request.QuestionCount,
            totalMarks = request.TotalMarks,
            instructions = request.Instructions,
            sourceMaterial = string.IsNullOrWhiteSpace(request.SourceMaterial)
                ? null
                : request.SourceMaterial.Trim()
        });

        using var response = await client.SendAsync(httpRequest, timeout.Token);
        var body = await response.Content.ReadAsStringAsync(timeout.Token);

        if (!response.IsSuccessStatusCode)
        {
            // Map provider errors to a domain exception without leaking the
            // request payload or any raw input in the message.
            string? code = null;
            string? message = null;
            try
            {
                using var errorDocument = JsonDocument.Parse(body);
                var errorRoot = errorDocument.RootElement;
                if (errorRoot.ValueKind == JsonValueKind.Object)
                {
                    if (errorRoot.TryGetProperty("error_code", out var errorCodeElement) && errorCodeElement.ValueKind == JsonValueKind.String)
                    {
                        code = errorCodeElement.GetString();
                    }
                    else if (errorRoot.TryGetProperty("code", out var codeElement) && codeElement.ValueKind == JsonValueKind.String)
                    {
                        code = codeElement.GetString();
                    }
                    if (errorRoot.TryGetProperty("message", out var messageElement) && messageElement.ValueKind == JsonValueKind.String)
                    {
                        message = messageElement.GetString();
                    }
                }
            }
            catch
            {
                // The provider returned a non-JSON error body; fall back to a
                // generic message rather than echoing raw content.
            }

            throw new DomainException(
                code ?? "AI_SERVICE_ERROR",
                message ?? "The AI service rejected the exam-generation request.");
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        var json = root.GetProperty("json").GetString()
            ?? throw new DomainException("AI_SERVICE_ERROR", "The AI service returned no exam JSON.");
        var model = root.GetProperty("model").GetString()
            ?? throw new DomainException("AI_SERVICE_ERROR", "The AI service returned no model.");
        var promptTokens = root.GetProperty("promptTokens").GetInt32();
        var completionTokens = root.GetProperty("completionTokens").GetInt32();
        var costUsd = root.GetProperty("costUsd").GetDecimal();

        return new AiExamResult(json, model, promptTokens, completionTokens, costUsd);
    }

    public async Task<AiAskResult> AskAsync(AiAskRequest request, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new ProviderNotConfiguredException(Name);
        }

        var question = request.Question.Trim();
        if (string.IsNullOrWhiteSpace(question))
        {
            throw new DomainException("INVALID_AI_REQUEST", "A question is required.");
        }

        var client = httpClientFactory.CreateClient("ai-service");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 10, 300)));

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/ai/chat");
        if (!string.IsNullOrWhiteSpace(_options.InternalApiKey))
        {
            httpRequest.Headers.Add("X-Internal-API-Key", _options.InternalApiKey);
        }

        httpRequest.Content = JsonContent.Create(new
        {
            question,
            subject = string.IsNullOrWhiteSpace(request.Subject) ? "عام" : request.Subject.Trim(),
            sourceMaterial = string.IsNullOrWhiteSpace(request.SourceMaterial)
                ? null
                : request.SourceMaterial.Trim(),
            audience = string.IsNullOrWhiteSpace(request.Audience) ? "teacher" : request.Audience.Trim(),
            history = (request.History ?? [])
                .Select(turn => new { role = turn.Role, content = turn.Content })
                .ToArray()
        });

        using var response = await client.SendAsync(httpRequest, timeout.Token);
        var body = await response.Content.ReadAsStringAsync(timeout.Token);
        if (!response.IsSuccessStatusCode)
        {
            string? code = null;
            string? message = null;
            try
            {
                using var errorDocument = JsonDocument.Parse(body);
                var errorRoot = errorDocument.RootElement;
                if (errorRoot.ValueKind == JsonValueKind.Object)
                {
                    if (errorRoot.TryGetProperty("error_code", out var errorCodeElement) &&
                        errorCodeElement.ValueKind == JsonValueKind.String)
                    {
                        code = errorCodeElement.GetString();
                    }
                    if (errorRoot.TryGetProperty("message", out var messageElement) &&
                        messageElement.ValueKind == JsonValueKind.String)
                    {
                        message = messageElement.GetString();
                    }
                }
            }
            catch
            {
                // Keep a generic message.
            }

            throw new DomainException(
                code ?? "AI_SERVICE_ERROR",
                message ?? "المساعد الذكي مش قادر يرد دلوقتي.");
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var answer = root.GetProperty("answer").GetString();
        var model = root.TryGetProperty("model", out var modelElement) ? modelElement.GetString() : Name;
        if (string.IsNullOrWhiteSpace(answer))
        {
            throw new DomainException("AI_SERVICE_ERROR", "الـ AI رجّع رد فاضي.");
        }

        return new AiAskResult(answer.Trim(), model ?? Name);
    }
}
