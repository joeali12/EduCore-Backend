using Amazon;
using Amazon.Runtime;
using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using EduCore.Application.Abstractions.Providers;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Providers;

public sealed class SesEmailProvider(
    IOptions<ProviderOptions> options,
    ILogger<SesEmailProvider> logger) : IEmailProvider
{
    private readonly SesOptions _options = options.Value.Ses;

    public string Name => "Amazon SES";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.FromAddress);

    public async Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody, CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new ProviderNotConfiguredException(Name);
        }

        using var client = CreateClient();
        var request = new SendEmailRequest
        {
            FromEmailAddress = string.IsNullOrWhiteSpace(_options.FromName)
                ? _options.FromAddress
                : $"{_options.FromName} <{_options.FromAddress}>",
            Destination = new Destination { ToAddresses = [to] },
            Content = new EmailContent
            {
                Simple = new Message
                {
                    Subject = new Content { Data = subject, Charset = "UTF-8" },
                    Body = new Body
                    {
                        Html = new Content { Data = htmlBody, Charset = "UTF-8" },
                        Text = string.IsNullOrWhiteSpace(textBody) ? null : new Content { Data = textBody, Charset = "UTF-8" }
                    }
                }
            }
        };

        try
        {
            var response = await client.SendEmailAsync(request, cancellationToken);
            return new ProviderSendResult(true, false, response.MessageId, null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Amazon SES delivery failed.");
            return new ProviderSendResult(false, false, null, "Email delivery failed.");
        }
    }

    private AmazonSimpleEmailServiceV2Client CreateClient()
    {
        var region = RegionEndpoint.GetBySystemName(string.IsNullOrWhiteSpace(_options.Region) ? "me-central-1" : _options.Region);
        return string.IsNullOrWhiteSpace(_options.AccessKeyId) || string.IsNullOrWhiteSpace(_options.SecretAccessKey)
            ? new AmazonSimpleEmailServiceV2Client(region)
            : new AmazonSimpleEmailServiceV2Client(new BasicAWSCredentials(_options.AccessKeyId, _options.SecretAccessKey), region);
    }
}
