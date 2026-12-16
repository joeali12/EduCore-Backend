using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.Options;
using Xunit;

namespace EduCore.Infrastructure.Tests;

public sealed class JwtAccessTokenServiceTests
{
    [Fact]
    public void Create_and_validate_round_trips()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AuthOptions
        {
            JwtEnabled = true,
            AccessSecret = "educore_demo1_access_secret_local_only_change_me",
            AccessTokenMinutes = 5
        });
        var jwt = new JwtAccessTokenService(options);
        var now = DateTimeOffset.Parse("2026-11-25T20:00:00Z");
        var (token, claims) = jwt.CreateAccessToken(
            Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb"),
            Guid.Parse("fe0dd267-13c6-4de5-a573-aa7a68d9903f"),
            Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"),
            1,
            now);

        var parsed = jwt.ValidateAccessToken(token, now.AddMinutes(1));
        Assert.NotNull(parsed);
        Assert.Equal(claims.Jti, parsed!.Jti);
        Assert.Equal(claims.UserId, parsed.UserId);
        Assert.Equal(claims.SessionId, parsed.SessionId);
        Assert.Equal(claims.TenantId, parsed.TenantId);
        Assert.Equal(1, parsed.PermissionsVersion);
    }
}
