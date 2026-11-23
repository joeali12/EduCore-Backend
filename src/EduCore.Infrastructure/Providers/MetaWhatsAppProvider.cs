using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EduCore.Application.Abstractions.Providers;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Providers;

public sealed class MetaWhatsAppProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<ProviderOptions> options,
    ILogger<MetaWhatsAppProvider> logger) : IWhatsAppProvider
{
    private readonly WhatsAppOptions _options = options.Value.WhatsApp;

    public string Name => "Meta WhatsApp Cloud API";
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.PhoneNumberId) &&
        !string.IsNullOrWhiteSpace(_options.AccessToken);

    public async Task<ProviderSendResult> SendAsync(
        string to,
        string template,
        IReadOnlyDictionary<string, string> parameters,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new ProviderNotConfiguredException(Name);
        }

        var client = httpClientFactory.CreateClient("whatsapp");
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"{_options.BaseUrl.TrimEnd('/')}/{_options.PhoneNumberId}/messages");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.AccessToken);
        request.Content = JsonContent.Create(new
        {
            messaging_product = "whatsapp",
            to = NormalizePhone(to),
            type = "template",
            template = new
            {
                name = string.IsNullOrWhiteSpace(template) ? _options.TemplateName : template,
                language = new { code = _options.LanguageCode },
                components = parameters.Count == 0
                    ? Array.Empty<object>()
                    : new object[]
                    {
                        new
                        {
                            type = "body",
                            parameters = parameters.OrderBy(x => x.Key, StringComparer.Ordinal)
                                .Select(x => new { type = "text", text = x.Value }).ToArray()
                        }
                    }
            }
        });

        using var response = await client.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("WhatsApp Cloud API request failed with status {Status}.", (int)response.StatusCode);
            return new ProviderSendResult(false, false, null, "WhatsApp provider request failed.");
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var id = document.RootElement.TryGetProperty("messages", out var messages) &&
                     messages.ValueKind == JsonValueKind.Array &&
                     messages.GetArrayLength() > 0 &&
                     messages[0].TryGetProperty("id", out var messageId)
                ? messageId.GetString()
                : null;
            return new ProviderSendResult(true, false, id, null);
        }
        catch (JsonException)
        {
            return new ProviderSendResult(true, false, null, null);
        }
    }

    private static string NormalizePhone(string value)
    {
        var digits = new string(value.Where(char.IsDigit).ToArray());
        return digits.StartsWith("20", StringComparison.Ordinal) ? digits : $"20{digits.TrimStart('0')}";
    }
}
