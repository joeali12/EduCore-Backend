using EduCore.Application.Abstractions.Providers;
using Microsoft.Extensions.Logging;

namespace EduCore.Infrastructure.Providers;

public sealed class SandboxEmailProvider(ILogger<SandboxEmailProvider> logger) : IEmailProvider
{
    public string Name => "Sandbox Email";
    public bool IsConfigured => true;

    public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody, CancellationToken cancellationToken)
    {
        logger.LogWarning("SANDBOX: no email was sent to {Recipient}. Subject: {Subject}", Mask(to), subject);
        return Task.FromResult(new ProviderSendResult(true, true, null, null));
    }

    private static string Mask(string value) => value.Length <= 4 ? "****" : $"{value[..2]}***{value[^1]}";
}

public sealed class SandboxSmsProvider(ILogger<SandboxSmsProvider> logger) : ISmsProvider
{
    public string Name => "Sandbox SMS";
    public bool IsConfigured => true;

    public Task<ProviderSendResult> SendAsync(string to, string message, CancellationToken cancellationToken)
    {
        logger.LogWarning("SANDBOX: no SMS was sent to {Recipient}.", Mask(to));
        return Task.FromResult(new ProviderSendResult(true, true, null, null));
    }

    private static string Mask(string value) => value.Length <= 4 ? "****" : $"{value[..2]}***{value[^1]}";
}

public sealed class SandboxWhatsAppProvider(ILogger<SandboxWhatsAppProvider> logger) : IWhatsAppProvider
{
    public string Name => "Sandbox WhatsApp";
    public bool IsConfigured => true;

    public Task<ProviderSendResult> SendAsync(string to, string template, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken)
    {
        logger.LogWarning("SANDBOX: no WhatsApp message was sent to {Recipient}. Template: {Template}", Mask(to), template);
        return Task.FromResult(new ProviderSendResult(true, true, null, null));
    }

    private static string Mask(string value) => value.Length <= 4 ? "****" : $"{value[..2]}***{value[^1]}";
}
