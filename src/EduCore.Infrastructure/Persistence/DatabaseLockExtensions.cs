using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Persistence;

/// <summary>
/// Transaction-scoped PostgreSQL advisory locks used to serialize capacity
/// checks with the write that consumes the reserved slot.
/// </summary>
public static class DatabaseLockExtensions
{
    /// <summary>
    /// Acquires a transaction-scoped advisory lock. Callers must already be in
    /// an explicit transaction so the lock covers the capacity check and the
    /// insert that consumes the slot.
    /// </summary>
    public static Task AcquireAdvisoryXactLockAsync(
        this EduCoreDbContext db,
        string key,
        CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "A capacity check requires an active database transaction so its lock and insert are atomic.");
        }

        return db.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended({0}, 0))",
            [key],
            cancellationToken);
    }
}
