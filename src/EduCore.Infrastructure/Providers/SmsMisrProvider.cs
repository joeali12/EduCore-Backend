using System.Net.Http.Json;
using System.Text.Json;
using EduCore.Application.Abstractions.Providers;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Providers;

public sealed class SmsMisrProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<ProviderOptions> options,
    ILogger<SmsMisrProvider> logger) : ISmsProvider
{
    private readonly SmsMisrOptions _options = options.Value.SmsMisr;

    public string Name => "SMS Misr";
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.Username) &&
        !string.IsNullOrWhiteSpace(_options.Password) &&
        !string.IsNullOrWhiteSpace(_options.Sender);

    public async Task<ProviderSendResult> SendAsync(string to, string message, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new ProviderNotConfiguredException(Name);
        }

        var client = httpClientFactory.CreateClient("smsmisr");
        var form = new Dictionary<string, string>
        {
            ["username"] = _options.Username!,
            ["password"] = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(_options.Password!)),
            ["sender"] = _options.Sender!,
            ["mobile"] = NormalizePhone(to),
            ["language"] = "1",
            ["message"] = message,
            ["environment"] = _options.Environment.ToString()
        };

        using var response = await client.PostAsync(_options.BaseUrl,
            new FormUrlEncodedContent(form), cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("SMS Misr request failed with status {Status}.", (int)response.StatusCode);
            return new ProviderSendResult(false, false, null, "SMS provider request failed.");
        }

        var code = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(body);
            code = document.RootElement.TryGetProperty("code", out var codeElement) ? codeElement.ToString() : string.Empty;
            if (code is "1901" or "1902")
            {
                return new ProviderSendResult(true, false, code, null);
            }
        }
        catch (JsonException)
        {
            logger.LogWarning("SMS Misr returned a non-JSON response.");
        }

        logger.LogError("SMS Misr rejected the message with response code {Code}.", code);
        return new ProviderSendResult(false, false, null, "SMS provider rejected the message.");
    }

    private static string NormalizePhone(string value)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        return digits.StartsWith("20", StringComparison.Ordinal) ? digits : $"20{digits.TrimStart('0')}";
    }
}
