namespace EduCore.Domain.Common;

public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class TenantContextRequiredException()
    : DomainException("TENANT_CONTEXT_REQUIRED", "A tenant context is required for this operation.");

public sealed class ProviderNotConfiguredException(string provider)
    : DomainException("PROVIDER_NOT_CONFIGURED", $"Provider '{provider}' is not configured. No live operation was attempted.");
