namespace EduCore.Contracts.Platform;

public sealed record RetentionPolicyResponse(Guid Id, Guid? TenantId, string DataClass, int RetentionMonths, bool Enabled);

public sealed record CreateRetentionPolicyRequest(Guid? TenantId, string DataClass, int RetentionMonths, bool Enabled);

public sealed record RetentionRunRequest(Guid? TenantId, string DataClass, bool DryRun);

public sealed record RetentionRunResponse(Guid Id, string DataClass, bool DryRun, string Status, DateTimeOffset CutoffAt, int AffectedCount, DateTimeOffset StartedAt, DateTimeOffset? CompletedAt);

public sealed record LegalHoldResponse(Guid Id, Guid TenantId, string EntityType, Guid EntityId, string Reason,
    Guid AppliedByUserId, DateTimeOffset AppliedAt, Guid? ReleasedByUserId, DateTimeOffset? ReleasedAt);

public sealed record CreateLegalHoldRequest(Guid TenantId, string EntityType, Guid EntityId, string Reason);

public sealed record AuditLogResponse(Guid Id, Guid? TenantId, string Action, string EntityType, Guid? EntityId, DateTimeOffset CreatedAt);
