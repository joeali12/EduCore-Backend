using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using Microsoft.Extensions.DependencyInjection;
using EduCore.Infrastructure.Options;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Fido2NetLib.Serialization;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Authentication;

public sealed class WebAuthnCeremony(IFido2 fido2, IOptions<WebAuthnOptions> options)
{
    // Test-authenticator payloads only. Real Fido2 options/responses use
    // ToJson/FromJson / FidoModelSerializerContext (base64url + enum handling).
    private static readonly JsonSerializerOptions TestPayloadJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly WebAuthnOptions _options = options.Value;

    public CredentialCreateOptions CreateRegisterOptions(User user, IReadOnlyList<WebAuthnCredential> existing)
    {
        var exclude = existing
            .Select(c => new PublicKeyCredentialDescriptor(c.CredentialId))
            .ToList();

        return fido2.RequestNewCredential(new RequestNewCredentialParams
        {
            User = new Fido2User
            {
                Id = user.Id.ToByteArray(),
                Name = user.Email,
                DisplayName = user.FullName
            },
            ExcludeCredentials = exclude,
            AuthenticatorSelection = new AuthenticatorSelection
            {
                AuthenticatorAttachment = AuthenticatorAttachment.Platform,
                ResidentKey = ResidentKeyRequirement.Discouraged,
                UserVerification = UserVerificationRequirement.Preferred
            },
            AttestationPreference = AttestationConveyancePreference.None
        });
    }

    public async Task<RegisteredPublicKeyCredential> VerifyRegistrationAsync(
        string attestationJson,
        string optionsJson,
        Func<byte[], CancellationToken, Task<bool>> isCredentialIdUniqueAsync,
        CancellationToken cancellationToken)
    {
        if (TryParseTestPayload(attestationJson, out var testPayload))
        {
            EnsureTestAuthenticatorsAllowed();
            return new RegisteredPublicKeyCredential
            {
                Id = DecodeBase64Url(testPayload.CredentialId),
                PublicKey = DecodeBase64Url(testPayload.PublicKey),
                SignCount = testPayload.SignCount
            };
        }

        var attestation = DeserializeAttestation(attestationJson);
        var originalOptions = CredentialCreateOptions.FromJson(optionsJson)
            ?? throw new DomainException("WEBAUTHN_INVALID", "Registration options are invalid.");

        return await fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
        {
            AttestationResponse = attestation,
            OriginalOptions = originalOptions,
            IsCredentialIdUniqueToUserCallback = async (args, ct) =>
                await isCredentialIdUniqueAsync(args.CredentialId, ct)
        }, cancellationToken);
    }

    public AssertionOptions CreateAssertOptions(IReadOnlyList<WebAuthnCredential> credentials)
    {
        var allowed = credentials
            .Select(c => new PublicKeyCredentialDescriptor(c.CredentialId))
            .ToList();

        return fido2.GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = allowed,
            UserVerification = UserVerificationRequirement.Preferred
        });
    }

    public async Task<VerifyAssertionResult> VerifyAssertionAsync(
        string assertionJson,
        string optionsJson,
        WebAuthnCredential stored,
        CancellationToken cancellationToken)
    {
        if (TryParseTestPayload(assertionJson, out var testPayload))
        {
            EnsureTestAuthenticatorsAllowed();
            var credentialId = DecodeBase64Url(testPayload.CredentialId);
            if (!credentialId.AsSpan().SequenceEqual(stored.CredentialId))
            {
                throw new DomainException("WEBAUTHN_INVALID", "Assertion credential does not match.");
            }

            if (testPayload.SignCount <= stored.SignCount)
            {
                throw new DomainException("WEBAUTHN_INVALID", "Authenticator sign counter did not increase.");
            }

            return new VerifyAssertionResult { SignCount = testPayload.SignCount };
        }

        var assertion = JsonSerializer.Deserialize(
                assertionJson,
                FidoModelSerializerContext.Default.AuthenticatorAssertionRawResponse)
            ?? throw new DomainException("WEBAUTHN_INVALID", "Assertion response is invalid.");
        var originalOptions = AssertionOptions.FromJson(optionsJson)
            ?? throw new DomainException("WEBAUTHN_INVALID", "Assertion options are invalid.");

        return await fido2.MakeAssertionAsync(new MakeAssertionParams
        {
            AssertionResponse = assertion,
            OriginalOptions = originalOptions,
            StoredPublicKey = stored.PublicKey,
            StoredSignatureCounter = stored.SignCount,
            IsUserHandleOwnerOfCredentialIdCallback = (args, ct) =>
                Task.FromResult(args.CredentialId.AsSpan().SequenceEqual(stored.CredentialId))
        }, cancellationToken);
    }

    public static byte[] NewChallenge() => RandomNumberGenerator.GetBytes(32);

    public string SerializeOptions(CredentialCreateOptions value) => value.ToJson();

    public string SerializeOptions(AssertionOptions value) => value.ToJson();

    public void EnsureTestAuthenticatorsAllowed()
    {
        if (!_options.AllowTestAuthenticators)
        {
            throw new DomainException("WEBAUTHN_INVALID", "Test authenticators are not enabled.");
        }
    }

    private static bool TryParseTestPayload(string json, out TestAuthenticatorPayload payload)
    {
        try
        {
            payload = JsonSerializer.Deserialize<TestAuthenticatorPayload>(json, TestPayloadJsonOptions)
                ?? new TestAuthenticatorPayload(false, string.Empty, string.Empty, 0);
            return payload.Test;
        }
        catch (JsonException)
        {
            payload = new TestAuthenticatorPayload(false, string.Empty, string.Empty, 0);
            return false;
        }
    }

    private static AuthenticatorAttestationRawResponse DeserializeAttestation(string attestationJson)
    {
        // Not present on FidoModelSerializerContext (unlike assertion). Reflection
        // STJ still honors the type's [JsonPropertyName] / Base64UrlConverter /
        // PublicKeyCredentialType converter, so browser camelCase + base64url
        // payloads deserialize without a custom naming policy.
        try
        {
            return JsonSerializer.Deserialize<AuthenticatorAttestationRawResponse>(attestationJson)
                ?? throw new DomainException("WEBAUTHN_INVALID", "Registration response is invalid.");
        }
        catch (JsonException)
        {
            throw new DomainException("WEBAUTHN_INVALID", "Registration response is invalid.");
        }
    }

    private static byte[] DecodeBase64Url(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }

        return Convert.FromBase64String(padded);
    }

    private sealed record TestAuthenticatorPayload(
        bool Test,
        string CredentialId,
        string PublicKey,
        uint SignCount);
}

public static class WebAuthnFido2Registration
{
    public static IServiceCollection AddWebAuthnFido2(this IServiceCollection services)
    {
        services.AddSingleton<IFido2>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<WebAuthnOptions>>().Value;
            return new Fido2(new Fido2Configuration
            {
                ServerDomain = options.ServerDomain,
                ServerName = options.ServerName,
                Origins = options.Origins.ToHashSet(),
                TimestampDriftTolerance = 300_000
            });
        });
        services.AddScoped<WebAuthnCeremony>();
        return services;
    }
}
