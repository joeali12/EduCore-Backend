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
                : request.SourceMaterial.Trim(),
            easyCount = request.EasyCount,
            mediumCount = request.MediumCount,
            hardCount = request.HardCount,
            questionTypes = request.QuestionTypes,
            allowGeneralKnowledge = request.AllowGeneralKnowledge
        });

        using var response = await SendAiRequestAsync(client, httpRequest, timeout.Token, cancellationToken);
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

        var client = httpClientFactory.CreateClient("ai-service");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 10, 300)));

        using var httpRequest = BuildChatHttpRequest("/api/ai/chat", request);
        using var response = await SendAiRequestAsync(client, httpRequest, timeout.Token, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(timeout.Token);
        if (!response.IsSuccessStatusCode)
        {
            ThrowMappedAiError(body, "المساعد الذكي مش قادر يرد دلوقتي.");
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

    public async IAsyncEnumerable<string> AskStreamAsync(
        AiAskRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new ProviderNotConfiguredException(Name);
        }

        var client = httpClientFactory.CreateClient("ai-service");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 10, 300)));

        using var httpRequest = BuildChatHttpRequest("/api/ai/chat/stream", request);
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        }
        catch (HttpRequestException)
        {
            throw new DomainException("AI_UNAVAILABLE", "Volt IQ مش متصل دلوقتي. تأكد إن خدمة الـ AI شغالة وحاول تاني.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DomainException("AI_TIMEOUT", "Volt IQ استغرق وقتًا طويلًا في الرد.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var errBody = await response.Content.ReadAsStringAsync(timeout.Token);
                ThrowMappedAiError(errBody, "Volt IQ مش قادر يرد دلوقتي.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var reader = new StreamReader(stream);
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();
                var line = await reader.ReadLineAsync(timeout.Token);
                if (line is null) break;
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                var payload = line["data:".Length..].Trim();
                if (string.IsNullOrWhiteSpace(payload)) continue;

                string? tokenChunk = null;
                bool done = false;
                try
                {
                    using var doc = JsonDocument.Parse(payload);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("token", out var tok) && tok.ValueKind == JsonValueKind.String)
                    {
                        tokenChunk = tok.GetString();
                    }
                    if (root.TryGetProperty("done", out var doneEl) && doneEl.ValueKind == JsonValueKind.True)
                    {
                        done = true;
                    }
                }
                catch
                {
                    // ignore malformed keepalive lines
                }

                if (!string.IsNullOrEmpty(tokenChunk))
                {
                    yield return tokenChunk;
                }
                if (done) break;
            }
        }
    }

    private HttpRequestMessage BuildChatHttpRequest(string path, AiAskRequest request)
    {
        var question = request.Question.Trim();
        if (string.IsNullOrWhiteSpace(question))
        {
            throw new DomainException("INVALID_AI_REQUEST", "A question is required.");
        }

        var httpRequest = new HttpRequestMessage(HttpMethod.Post, path);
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
        return httpRequest;
    }

    private static void ThrowMappedAiError(string body, string fallback)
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
            // Keep generic fallback.
        }

        throw new DomainException(code ?? "AI_SERVICE_ERROR", message ?? fallback);
    }

    public async Task<AiProviderStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            return new AiProviderStatus(false, Name, null, "خدمة الذكاء الاصطناعي غير مفعّلة.");
        }

        try
        {
            var client = httpClientFactory.CreateClient("ai-service");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            using var response = await client.GetAsync("/api/health", timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                return new AiProviderStatus(false, Name, null, $"خدمة الـ AI رجّعت {(int)response.StatusCode}.");
            }

            var body = await response.Content.ReadAsStringAsync(timeout.Token);
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var provider = root.TryGetProperty("ai_provider", out var p) ? p.GetString() : Name;
            var model = root.TryGetProperty("model", out var m) && m.ValueKind == JsonValueKind.String
                ? m.GetString()
                : root.TryGetProperty("ai_model", out var am) && am.ValueKind == JsonValueKind.String
                    ? am.GetString()
                    : null;
            return new AiProviderStatus(true, provider ?? Name, model);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new AiProviderStatus(false, Name, null, "خدمة الذكاء الاصطناعي غير متصلة حاليًا.");
        }
    }

    private static async Task<HttpResponseMessage> SendAiRequestAsync(
        HttpClient client,
        HttpRequestMessage request,
        CancellationToken timeoutToken,
        CancellationToken callerToken)
    {
        try
        {
            return await client.SendAsync(request, timeoutToken);
        }
        catch (HttpRequestException)
        {
            throw new DomainException("AI_UNAVAILABLE", "المساعد الذكي مش شغال دلوقتي. تأكد إن خدمة الـ AI شغالة وحاول تاني.");
        }
        catch (TaskCanceledException) when (!callerToken.IsCancellationRequested)
        {
            throw new DomainException("AI_TIMEOUT", "المساعد الذكي استغرق وقتًا طويلًا في الرد. جرّب سؤالًا أقصر.");
        }
    }
}
