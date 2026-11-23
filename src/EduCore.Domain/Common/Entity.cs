namespace EduCore.Domain.Common;

/// <summary>Base type for persisted entities.</summary>
public abstract class Entity
{
    public Guid Id { get; set; } = Guid.NewGuid();
}

/// <summary>Marks an entity whose rows belong to exactly one tenant.</summary>
public interface ITenantOwned
{
    Guid TenantId { get; set; }
}

/// <summary>Base type for tenant-owned rows. RLS and EF filters both use TenantId.</summary>
public abstract class TenantEntity : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Base type for global identity/platform rows without a tenant owner.</summary>
public abstract class GlobalEntity : Entity
{
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Row-level concurrency token exposed for ETags where required.</summary>
public interface IConcurrencyAware;
