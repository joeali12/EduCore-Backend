using EduCore.Contracts.Auth;
using EduCore.Domain.Common;
using EduCore.Domain.Platform;

namespace EduCore.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
    DateOnly TodayUtc { get; }
}

public interface ICurrentPrincipal
{
    Guid? UserId { get; }
    /// <summary>Owner/admin who started the session when acting as a teacher; otherwise null.</summary>
    Guid? RealUserId { get; }
    Guid? ActingAsUserId { get; }
    Guid? TenantId { get; }
    bool IsPlatformOperator { get; }
    IReadOnlySet<string> Permissions { get; }
    bool HasPermission(string permission);
}

public interface ITenantContextAccessor : ICurrentPrincipal
{
    void SetUser(Guid userId, bool isPlatformOperator);
    /// <summary>
    /// Owner impersonation: effective <see cref="ICurrentPrincipal.UserId"/> becomes the teacher
    /// (for TeacherScope + RLS), while <see cref="ICurrentPrincipal.RealUserId"/> stays the owner.
    /// </summary>
    void SetActingAs(Guid realUserId, Guid teacherUserId);
    void ClearActingAs();
    void SetTenant(Guid tenantId, int permissionsVersion, IReadOnlyCollection<string> permissions);
    void Clear();
}

public interface IPasswordService
{
    string Hash(string password);
    bool Verify(string passwordHash, string password);
}

public interface IOpaqueTokenService
{
    string CreateToken(int bytes = 32);
    string HashToken(string token);
}

public interface IAuditWriter
{
    Task WriteAsync(
        Guid? tenantId,
        Guid? actorUserId,
        AuditActorType actorType,
        string action,
        string entityType,
        Guid? entityId,
        object? oldValues,
        object? newValues,
        string? ipHash,
        string? traceId,
        CancellationToken cancellationToken);
}

public interface IOutboxWriter
{
    Task EnqueueAsync(
        Guid? tenantId,
        string eventType,
        string aggregateType,
        Guid aggregateId,
        object payload,
        CancellationToken cancellationToken);
}

public interface IBackgroundJobQueue
{
    Task<Guid> EnqueueAsync(
        Guid? tenantId,
        string jobType,
        object payload,
        DateTimeOffset? scheduledAt,
        string? idempotencyKey,
        CancellationToken cancellationToken);
}
