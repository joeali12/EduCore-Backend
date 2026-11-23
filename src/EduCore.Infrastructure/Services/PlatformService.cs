using EduCore.Application.Abstractions.Services;
using EduCore.Contracts.Platform;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Infrastructure.Services;

public sealed class PlatformService(Persistence.EduCoreDbContext db) : IPlatformService
{
    public async Task<IReadOnlyList<AuditLogResponse>> ListAuditLogsAsync(int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 500);
        var logs = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
        return logs.Select(x => new AuditLogResponse(x.Id, x.TenantId, x.Action, x.EntityType, x.EntityId, x.CreatedAt)).ToList();
    }
}
