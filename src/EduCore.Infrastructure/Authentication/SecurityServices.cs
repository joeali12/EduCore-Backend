using System.Security.Cryptography;
using System.Text;
using EduCore.Application.Abstractions;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Authentication;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    public DateOnly TodayUtc => DateOnly.FromDateTime(DateTime.UtcNow);
}

public sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<object> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(new object(), password);

    public bool Verify(string passwordHash, string password)
    {
        var result = _hasher.VerifyHashedPassword(new object(), passwordHash, password);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }
}

public sealed class OpaqueTokenService : IOpaqueTokenService
{
    public string CreateToken(int bytes = 32) =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}

public sealed class PasswordPolicy(IOptions<AuthOptions> options)
{
    public void Validate(string password)
    {
        var minimum = Math.Max(12, options.Value.PasswordMinLength);
        if (string.IsNullOrWhiteSpace(password) || password.Length < minimum)
        {
            throw new DomainException("WEAK_PASSWORD", $"Password must be at least {minimum} characters.");
        }

        if (password.Length > 256)
        {
            throw new DomainException("WEAK_PASSWORD", "Password is too long.");
        }
    }
}

public static class Hashing
{
    public static string? Optional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }
}
