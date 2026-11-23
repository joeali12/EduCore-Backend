using System.Data;
using System.Text;
using Dapper;
using EduCore.Application.Abstractions;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EduCore.Infrastructure.Services;

internal static class TenantScope
{
    public static Guid RequireTenant(ITenantContextAccessor context) =>
        context.TenantId ?? throw new TenantContextRequiredException();

    public static Guid RequireUser(ITenantContextAccessor context) =>
        context.UserId ?? throw new DomainException("AUTHENTICATION_REQUIRED", "An authenticated user is required.");
}

internal readonly record struct PageCursor(DateTimeOffset CreatedAt, Guid Id)
{
    public static string? Encode(DateTimeOffset createdAt, Guid id) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes($"{createdAt.UtcTicks}:{id:N}"))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static PageCursor? Decode(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return null;
        }

        try
        {
            var raw = cursor.Replace('-', '+').Replace('_', '/');
            raw = raw.PadRight(raw.Length + ((4 - raw.Length % 4) % 4), '=');
            var text = Encoding.UTF8.GetString(Convert.FromBase64String(raw));
            var parts = text.Split(':');
            return new PageCursor(new DateTimeOffset(long.Parse(parts[0]), TimeSpan.Zero), Guid.Parse(parts[1]));
        }
        catch
        {
            throw new DomainException("INVALID_CURSOR", "The pagination cursor is invalid.");
        }
    }
}

public sealed class NumberSequence(EduCoreDbContext db, ITenantContextAccessor tenantContext)
{
    public async Task<long> NextAsync(string name, CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.RequireTenant(tenantContext);
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        const string sql = """
            INSERT INTO tenancy.tenant_sequences (id, tenant_id, name, next_value, created_at, updated_at)
            VALUES (@Id, @TenantId, @Name, 2, now(), now())
            ON CONFLICT (tenant_id, name)
            DO UPDATE SET next_value = tenancy.tenant_sequences.next_value + 1, updated_at = now()
            RETURNING next_value - 1;
            """;

        return await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            sql,
            new { Id = Guid.NewGuid(), TenantId = tenantId, Name = name },
            db.Database.CurrentTransaction?.GetDbTransaction(),
            cancellationToken: cancellationToken));
    }

    public async Task<string> NextFormattedAsync(string name, string prefix, CancellationToken cancellationToken)
    {
        var value = await NextAsync(name, cancellationToken);
        return $"{prefix}-{DateTime.UtcNow:yyyy}-{value:000000}";
    }
}

internal static class ExcelSafety
{
    public static string? Text(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? $"'{value}" : value;
    }
}
