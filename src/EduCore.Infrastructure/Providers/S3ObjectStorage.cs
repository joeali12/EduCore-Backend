using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using EduCore.Application.Abstractions.Providers;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Providers;

public sealed class S3ObjectStorage(IOptions<ProviderOptions> options) : IObjectStorage
{
    private readonly S3Options _options = options.Value.S3;

    public string Name => "Amazon S3";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.Bucket);

    public Task<ObjectUploadTicket> CreateUploadUrlAsync(string objectKey, string contentType, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var client = CreateClient();
        var url = client.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = _options.Bucket,
            Key = objectKey,
            Verb = HttpVerb.PUT,
            Expires = DateTime.UtcNow.Add(lifetime),
            ContentType = contentType
        });
        return Task.FromResult(new ObjectUploadTicket(ToBrowserUrl(url), objectKey, DateTimeOffset.UtcNow.Add(lifetime)));
    }

    public Task<string> CreateDownloadUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        if (!string.IsNullOrWhiteSpace(_options.CloudFrontDomain) &&
            !string.IsNullOrWhiteSpace(_options.CloudFrontKeyPairId) &&
            !string.IsNullOrWhiteSpace(_options.CloudFrontPrivateKeyPem))
        {
            return Task.FromResult(CreateCloudFrontSignedUrl(objectKey, lifetime));
        }

        using var client = CreateClient();
        var url = client.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = _options.Bucket,
            Key = objectKey,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(lifetime)
        });
        return Task.FromResult(ToBrowserUrl(url));
    }

    public async Task<ObjectMetadata?> GetMetadataAsync(string objectKey, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var client = CreateClient();
        try
        {
            var response = await client.GetObjectMetadataAsync(new GetObjectMetadataRequest
            {
                BucketName = _options.Bucket,
                Key = objectKey
            }, cancellationToken);
            return new ObjectMetadata(response.Headers.ContentLength, response.ContentType, response.ETag);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<ObjectMetadata> PutObjectAsync(string objectKey, string contentType, Stream content, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var client = CreateClient();
        var response = await client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _options.Bucket,
            Key = objectKey,
            ContentType = contentType,
            InputStream = content,
            AutoCloseStream = false
        }, cancellationToken);
        if (content.CanSeek)
        {
            content.Position = 0;
        }
        return new ObjectMetadata(content.CanSeek ? content.Length : 0, contentType, response.ETag);
    }

    public async Task DeleteAsync(string objectKey, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var client = CreateClient();
        await client.DeleteObjectAsync(new DeleteObjectRequest
        {
            BucketName = _options.Bucket,
            Key = objectKey
        }, cancellationToken);
    }

    private AmazonS3Client CreateClient()
    {
        var config = new AmazonS3Config
        {
            RegionEndpoint = RegionEndpoint.GetBySystemName(string.IsNullOrWhiteSpace(_options.Region) ? "me-central-1" : _options.Region),
            ForcePathStyle = _options.ForcePathStyle
        };
        if (!string.IsNullOrWhiteSpace(_options.ServiceUrl))
        {
            config.ServiceURL = _options.ServiceUrl;
        }

        return string.IsNullOrWhiteSpace(_options.AccessKeyId) || string.IsNullOrWhiteSpace(_options.SecretAccessKey)
            ? new AmazonS3Client(config)
            : new AmazonS3Client(new BasicAWSCredentials(_options.AccessKeyId, _options.SecretAccessKey), config);
    }

    private string CreateCloudFrontSignedUrl(string objectKey, TimeSpan lifetime)
    {
        var domain = _options.CloudFrontDomain!.TrimEnd('/');
        var resource = $"https://{domain}/{objectKey.TrimStart('/')}";
        var expires = DateTimeOffset.UtcNow.Add(lifetime).ToUnixTimeSeconds();
        var policy = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["Statement"] = new[]
            {
                new Dictionary<string, object>
                {
                    ["Resource"] = resource,
                    ["Condition"] = new Dictionary<string, object>
                    {
                        ["DateLessThan"] = new Dictionary<string, object> { ["AWS:EpochTime"] = expires }
                    }
                }
            }
        });

        var policyBytes = Encoding.UTF8.GetBytes(policy);
        using var rsa = RSA.Create();
        rsa.ImportFromPem(_options.CloudFrontPrivateKeyPem!.Replace("\\n", "\n", StringComparison.Ordinal));
        var signature = rsa.SignData(policyBytes, HashAlgorithmName.SHA1, RSASignaturePadding.Pkcs1);
        var encodedPolicy = Convert.ToBase64String(policyBytes).Replace('+', '-').Replace('=', '_').Replace('/', '~');
        var encodedSignature = Convert.ToBase64String(signature).Replace('+', '-').Replace('=', '_').Replace('/', '~');
        return $"{resource}?Policy={encodedPolicy}&Signature={encodedSignature}&Key-Pair-Id={Uri.EscapeDataString(_options.CloudFrontKeyPairId!)}";
    }

    private string ToBrowserUrl(string url)
    {
        var internalUrl = _options.ServiceUrl?.TrimEnd('/');
        var publicUrl = _options.PublicServiceUrl?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(internalUrl) || string.IsNullOrWhiteSpace(publicUrl) ||
            string.Equals(internalUrl, publicUrl, StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        return url.Replace(internalUrl, publicUrl, StringComparison.OrdinalIgnoreCase);
    }

    private void EnsureConfigured()
    {
        if (!IsConfigured)
        {
            throw new ProviderNotConfiguredException(Name);
        }
    }
}
