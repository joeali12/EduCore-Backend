using EduCore.Application.Abstractions;

namespace EduCore.Infrastructure.Persistence;

public sealed class TenantContext : ITenantContextAccessor
{
    private readonly HashSet<string> _permissions = new(StringComparer.Ordinal);

    public Guid? UserId { get; private set; }
    public Guid? TenantId { get; private set; }
    public bool IsPlatformOperator { get; private set; }
    public int PermissionsVersion { get; private set; }
    public IReadOnlySet<string> Permissions => _permissions;

    public void SetUser(Guid userId, bool isPlatformOperator)
    {
        UserId = userId;
        IsPlatformOperator = isPlatformOperator;
    }

    public void SetTenant(Guid tenantId, int permissionsVersion, IReadOnlyCollection<string> permissions)
    {
        TenantId = tenantId;
        PermissionsVersion = permissionsVersion;
        _permissions.Clear();
        foreach (var permission in permissions)
        {
            _permissions.Add(permission);
        }
    }

    public bool HasPermission(string permission) =>
        _permissions.Contains(permission);

    public void Clear()
    {
        UserId = null;
        TenantId = null;
        IsPlatformOperator = false;
        PermissionsVersion = 0;
        _permissions.Clear();
    }
}
