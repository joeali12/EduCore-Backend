namespace EduCore.Application.Abstractions.Providers;

public sealed record PaymentCheckoutRequest(
    Guid TenantId,
    Guid PaymentId,
    decimal Amount,
    string Currency,
    string Description,
    string? CustomerName,
    string? CustomerEmail,
    string? CustomerPhone);

public sealed record PaymentCheckoutResult(
    string Provider,
    string ProviderOrderId,
    string CheckoutUrl,
    DateTimeOffset ExpiresAt);

public enum PaymentEventKind { Payment = 0, Refund = 1, Void = 2 }

public sealed record PaymentWebhookResult(
    bool IsValid,
    string Provider,
    string ProviderEventId,
    string? ProviderOrderId,
    decimal Amount,
    string Currency,
    bool Success,
    string RawPayload,
    bool Pending = false,
    PaymentEventKind Kind = PaymentEventKind.Payment,
    decimal RefundedAmount = 0m,
    bool IsVoided = false,
    string? ParentTransactionId = null,
    string? MerchantOrderId = null);

public sealed record ProviderPaymentStatus(
    string Provider,
    string ProviderOrderId,
    string Status,
    decimal Amount,
    string Currency,
    string? MerchantOrderId = null,
    decimal RefundedAmount = 0m);

public interface IPaymentProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<PaymentCheckoutResult> CreateCheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken);
    Task<PaymentWebhookResult> VerifyWebhookAsync(string rawBody, string? signature, CancellationToken cancellationToken);
    Task<ProviderPaymentStatus> GetStatusAsync(string providerOrderId, CancellationToken cancellationToken);
}

public sealed record ProviderSendResult(bool Sent, bool Simulated, string? ProviderMessageId, string? Error);

public interface IEmailProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody, CancellationToken cancellationToken);
}

public interface ISmsProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<ProviderSendResult> SendAsync(string to, string message, CancellationToken cancellationToken);
}

public interface IWhatsAppProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<ProviderSendResult> SendAsync(string to, string template, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken);
}

public sealed record ObjectUploadTicket(string Url, string ObjectKey, DateTimeOffset ExpiresAt);

public sealed record ObjectMetadata(long SizeBytes, string? ContentType, string? ETag);

public interface IObjectStorage
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<ObjectUploadTicket> CreateUploadUrlAsync(string objectKey, string contentType, TimeSpan lifetime, CancellationToken cancellationToken);
    Task<string> CreateDownloadUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken);
    Task<ObjectMetadata?> GetMetadataAsync(string objectKey, CancellationToken cancellationToken);
    Task<ObjectMetadata> PutObjectAsync(string objectKey, string contentType, Stream content, CancellationToken cancellationToken);
    Task DeleteAsync(string objectKey, CancellationToken cancellationToken);
}

public sealed record AiExamRequest(
    string Subject,
    string Topic,
    int QuestionCount,
    decimal TotalMarks,
    string? Instructions,
    string? SourceMaterial = null,
    int? EasyCount = null,
    int? MediumCount = null,
    int? HardCount = null,
    IReadOnlyList<string>? QuestionTypes = null,
    bool AllowGeneralKnowledge = false);

public sealed record AiExamResult(
    string Json,
    string Model,
    int PromptTokens,
    int CompletionTokens,
    decimal CostUsd);

public sealed record AiAskTurn(string Role, string Content);

public sealed record AiAskRequest(
    string Question,
    string? SourceMaterial,
    string? Subject = null,
    IReadOnlyList<AiAskTurn>? History = null,
    string Audience = "teacher");

public sealed record AiAskResult(string Answer, string Model);

public sealed record AiProviderStatus(bool Available, string Provider, string? Model, string? Message = null);

public interface IAiProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<AiExamResult> GenerateExamAsync(AiExamRequest request, CancellationToken cancellationToken);
    Task<AiAskResult> AskAsync(AiAskRequest request, CancellationToken cancellationToken);
    async IAsyncEnumerable<string> AskStreamAsync(
        AiAskRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var result = await AskAsync(request, cancellationToken);
        if (!string.IsNullOrEmpty(result.Answer))
        {
            yield return result.Answer;
        }
    }
    Task<AiProviderStatus> GetStatusAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new AiProviderStatus(IsConfigured, Name, null));
}

public sealed record OutboxMessage(
    Guid Id,
    Guid? TenantId,
    string EventType,
    string AggregateType,
    Guid AggregateId,
    string PayloadJson,
    int Attempts);

public interface IOutboxTransport
{
    Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken);
}
