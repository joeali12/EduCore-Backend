using System.Text.Json;
using EduCore.Api.Infrastructure;
using EduCore.Application.Abstractions;
using EduCore.Contracts.Common;
using EduCore.Domain.Common;
using EduCore.Domain.Identity;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using Fido2NetLib;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EduCore.Infrastructure.Tests;

/// <summary>
/// Fast, docker-free checks for WebAuthn Fido2 JSON round-trip and the
/// download route's any-permission filter (Model B FilesRead).
/// </summary>
public sealed class WebAuthnJsonAndDownloadPermissionTests
{
    [Fact]
    public void WebAuthn_register_options_round_trip_via_fido_tojson()
    {
        var ceremony = CreateCeremony();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "ops@educore.example",
            NormalizedEmail = "OPS@EDUCORE.EXAMPLE",
            FullName = "Ops",
            PasswordHash = "x",
            Status = UserStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        var options = ceremony.CreateRegisterOptions(user, []);
        var json = ceremony.SerializeOptions(options);
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty("challenge", out var challenge));
        // Fido2 base64url challenges omit '+', '/', and '=' padding.
        var challengeText = challenge.GetString();
        Assert.False(string.IsNullOrEmpty(challengeText));
        Assert.DoesNotContain("+", challengeText, StringComparison.Ordinal);
        Assert.DoesNotContain("/", challengeText, StringComparison.Ordinal);
        Assert.DoesNotContain("=", challengeText, StringComparison.Ordinal);

        var restored = CredentialCreateOptions.FromJson(json);
        Assert.Equal(options.Challenge, restored.Challenge);
        Assert.Equal(options.Rp.Id, restored.Rp.Id);
    }

    [Fact]
    public void WebAuthn_assert_options_round_trip_via_fido_tojson()
    {
        var ceremony = CreateCeremony();
        var credential = new WebAuthnCredential
        {
            UserId = Guid.NewGuid(),
            CredentialId = [1, 2, 3, 4],
            PublicKey = [5, 6, 7, 8],
            SignCount = 1,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        var options = ceremony.CreateAssertOptions([credential]);
        var json = ceremony.SerializeOptions(options);
        var restored = AssertionOptions.FromJson(json);
        Assert.Equal(options.Challenge, restored.Challenge);
        Assert.Single(restored.AllowCredentials!);
        Assert.Equal(credential.CredentialId, restored.AllowCredentials![0].Id);
    }

    [Fact]
    public async Task Download_any_permission_filter_allows_files_read_without_upload()
    {
        var filter = new AnyPermissionFilter(
        [
            PermissionNames.FilesUpload,
            PermissionNames.FilesRead,
            PermissionNames.UsersManage
        ]);
        var principal = new StubPrincipal(
            tenantId: Guid.NewGuid(),
            permissions: new HashSet<string>(StringComparer.Ordinal) { PermissionNames.FilesRead });
        var nextCalled = false;

        var result = await filter.InvokeAsync(
            CreateFilterContext(principal),
            _ =>
            {
                nextCalled = true;
                return ValueTask.FromResult<object?>(Results.Ok());
            });

        Assert.True(nextCalled);
        Assert.IsAssignableFrom<IResult>(result);
    }

    [Fact]
    public async Task Download_any_permission_filter_rejects_principal_without_file_permissions()
    {
        var filter = new AnyPermissionFilter(
        [
            PermissionNames.FilesUpload,
            PermissionNames.FilesRead,
            PermissionNames.UsersManage
        ]);
        var principal = new StubPrincipal(
            tenantId: Guid.NewGuid(),
            permissions: new HashSet<string>(StringComparer.Ordinal) { PermissionNames.StudentsRead });

        var result = await filter.InvokeAsync(
            CreateFilterContext(principal),
            _ => ValueTask.FromResult<object?>(Results.Ok()));

        var status = Assert.IsAssignableFrom<IStatusCodeHttpResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, status.StatusCode);
    }

    [Fact]
    public void Attestation_json_deserializes_browser_shaped_camelCase_payload()
    {
        // AuthenticatorAttestationRawResponse is not on FidoModelSerializerContext;
        // default STJ still works via [JsonPropertyName]/[JsonConverter] attributes.
        var json = """
            {"id":"YWJj","rawId":"YWJj","type":"public-key","response":{"attestationObject":"YWJj","clientDataJSON":"YWJj","transports":[]},"clientExtensionResults":{}}
            """;
        var attestation = System.Text.Json.JsonSerializer.Deserialize<Fido2NetLib.AuthenticatorAttestationRawResponse>(json);
        Assert.NotNull(attestation);
        Assert.Equal("YWJj", attestation!.Id);
        Assert.Equal(new byte[] { 0x61, 0x62, 0x63 }, attestation.RawId);
        Assert.Equal(Fido2NetLib.Objects.PublicKeyCredentialType.PublicKey, attestation.Type);
    }

    [Fact]
    public void Production_example_webauthn_server_domain_is_registrable_suffix_of_app_origin()
    {
        var appsettingsPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "src", "EduCore.Api", "appsettings.json"));
        using var doc = JsonDocument.Parse(File.ReadAllText(appsettingsPath));
        var webAuthn = doc.RootElement.GetProperty("Auth").GetProperty("WebAuthn");
        var serverDomain = webAuthn.GetProperty("ServerDomain").GetString();
        var origin = webAuthn.GetProperty("Origins")[0].GetString();
        Assert.Equal("educore.example", serverDomain);
        Assert.Equal("https://app.educore.example", origin);
        Assert.False(
            serverDomain!.StartsWith("api.", StringComparison.OrdinalIgnoreCase),
            "rp.id must not be the API host when the ceremony origin is the app host.");
    }

    private static WebAuthnCeremony CreateCeremony()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new WebAuthnOptions
        {
            ServerDomain = "educore.example",
            ServerName = "EduCore",
            Origins = ["https://app.educore.example"],
            AllowTestAuthenticators = false
        });
        IFido2 fido2 = new Fido2(new Fido2Configuration
        {
            ServerDomain = options.Value.ServerDomain,
            ServerName = options.Value.ServerName,
            Origins = options.Value.Origins.ToHashSet(),
            TimestampDriftTolerance = 300_000
        });
        return new WebAuthnCeremony(fido2, options);
    }

    private static EndpointFilterInvocationContext CreateFilterContext(ICurrentPrincipal principal)
    {
        var http = new DefaultHttpContext();
        var services = new ServiceCollection();
        services.AddSingleton(principal);
        http.RequestServices = services.BuildServiceProvider();
        return new DefaultEndpointFilterInvocationContext(http, Array.Empty<object>());
    }

    private sealed class StubPrincipal(Guid? tenantId, IReadOnlySet<string> permissions) : ICurrentPrincipal
    {
        public Guid? UserId => Guid.NewGuid();
        public Guid? RealUserId => null;
        public Guid? ActingAsUserId => null;
        public Guid? TenantId => tenantId;
        public bool IsPlatformOperator => false;
        public IReadOnlySet<string> Permissions => permissions;
        public bool HasPermission(string permission) => permissions.Contains(permission);
    }
}
