using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using EduCore.Application.Abstractions;

namespace EduCore.Infrastructure.Authentication;

/// <summary>
/// In-process fixed-window limiter for dimensions the HTTP middleware cannot
/// see before model binding, such as a normalized account email or a tenant id.
/// This complements the per-IP ASP.NET rate limiter. A multi-instance
/// deployment should replace it with a shared store; the interface is kept
/// deliberately small so that swap does not affect endpoints.
/// </summary>
public sealed class AccountRateLimiter(IClock clock)
{
    private readonly ConcurrentDictionary<string, Window> _windows = new(StringComparer.Ordinal);
    private long _acquisitions;

    public bool TryAcquire(string key, int permitLimit, TimeSpan window)
    {
        if (permitLimit < 1 || window <= TimeSpan.Zero)
        {
            return false;
        }

        if (Interlocked.Increment(ref _acquisitions) % 1024 == 0)
        {
            RemoveExpired();
        }

        var current = _windows.GetOrAdd(key, _ => new Window(clock.UtcNow.Add(window)));
        lock (current)
        {
            var now = clock.UtcNow;
            if (now >= current.ResetAt)
            {
                current.Count = 0;
                current.ResetAt = now.Add(window);
            }

            if (current.Count >= permitLimit)
            {
                return false;
            }

            current.Count++;
            return true;
        }
    }

    public static string KeyForEmail(string email) =>
        "email:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())));

    public static string KeyForToken(string token) =>
        "token:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private void RemoveExpired()
    {
        var now = clock.UtcNow;
        foreach (var pair in _windows)
        {
            if (now >= pair.Value.ResetAt)
            {
                _windows.TryRemove(pair.Key, out _);
            }
        }
    }

    private sealed class Window(DateTimeOffset resetAt)
    {
        public int Count;
        public DateTimeOffset ResetAt = resetAt;
    }
}
