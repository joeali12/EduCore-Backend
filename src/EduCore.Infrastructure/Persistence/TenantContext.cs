using EduCore.Application.Abstractions;

namespace EduCore.Infrastructure.Persistence;

public sealed class TenantContext : ITenantContextAccessor
{
    private readonly HashSet<string> _permissions = new(StringComparer.Ordinal);

    public Guid? UserId { get; private set; }
    public Guid? RealUserId { get; private set; }
    public Guid? ActingAsUserId { get; private set; }
    public Guid? TenantId { get; private set; }
    public bool IsPlatformOperator { get; private set; }
    public int PermissionsVersion { get; private set; }
    public IReadOnlySet<string> Permissions => _permissions;

    public void SetUser(Guid userId, bool isPlatformOperator)
    {
        UserId = userId;
        RealUserId = null;
        ActingAsUserId = null;
        IsPlatformOperator = isPlatformOperator;
    }

    public void SetActingAs(Guid realUserId, Guid teacherUserId)
    {
        if (realUserId == Guid.Empty || teacherUserId == Guid.Empty)
        {
            throw new ArgumentException("Act-as requires both the real owner id and the teacher id.");
        }

        RealUserId = realUserId;
        ActingAsUserId = teacherUserId;
        UserId = teacherUserId;
        IsPlatformOperator = false;
    }

    public void ClearActingAs()
    {
        if (RealUserId is { } real)
        {
            UserId = real;
        }

        RealUserId = null;
        ActingAsUserId = null;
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
        RealUserId = null;
        ActingAsUserId = null;
        TenantId = null;
        IsPlatformOperator = false;
        PermissionsVersion = 0;
        _permissions.Clear();
    }
}
