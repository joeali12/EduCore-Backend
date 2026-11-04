using EduCore.Domain.Common;

namespace EduCore.Domain.Finance;

public sealed class Invoice : TenantEntity
{
    public string Number { get; set; } = string.Empty;
    public Guid? StudentId { get; set; }
    public Guid? GroupId { get; set; }
    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public string Currency { get; set; } = "EGP";
    public decimal Subtotal { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? VoidedByUserId { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
}

public sealed class InvoiceLine : TenantEntity
{
    public Guid InvoiceId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; } = 1m;
    public decimal UnitAmount { get; set; }
    public decimal LineAmount { get; set; }
    public int SortOrder { get; set; }
}

public sealed class Payment : TenantEntity
{
    public string Number { get; set; } = string.Empty;
    public Guid StudentId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public PaymentMethod Method { get; set; }
    public PaymentSource Source { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? Provider { get; set; }
    public string? ProviderReference { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public Guid RecordedByUserId { get; set; }
    public string? Notes { get; set; }
}

public sealed class PaymentAllocation : TenantEntity
{
    public Guid PaymentId { get; set; }
    public Guid InvoiceId { get; set; }
    public decimal Amount { get; set; }
    public decimal ReversedAmount { get; set; }
}

/// <summary>
/// Immutable link between one reversal and the allocation it reduced. A single
/// allocation can be touched by several partial reversals, so the lineage must
/// be a ledger rather than a single overwritten foreign key.
/// </summary>
public sealed class ReversalAllocation : TenantEntity
{
    public Guid ReversalId { get; set; }
    public Guid PaymentAllocationId { get; set; }
    public decimal Amount { get; set; }
}

public sealed class Reversal : TenantEntity
{
    public Guid? PaymentId { get; set; }
    public Guid? InvoiceId { get; set; }
    public ReversalType Type { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public string Reason { get; set; } = string.Empty;
    public string? ProviderReference { get; set; }
    /// <summary>
    /// Client-supplied Idempotency-Key retained on the append-only reversal row.
    /// The platform record enforces replay for the retention window; this column
    /// lets the service fail closed if the record was cleaned up and the same
    /// key is submitted again.
    /// </summary>
    public string? IdempotencyKey { get; set; }
    public Guid CreatedByUserId { get; set; }
}

public sealed class PaymentAttempt : TenantEntity
{
    public Guid? PaymentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string ProviderOrderId { get; set; } = string.Empty;
    public string? ProviderEventId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public PaymentAttemptStatus Status { get; set; } = PaymentAttemptStatus.Created;
    public string? RequestJson { get; set; }
    public string? ResponseJson { get; set; }
}

public sealed class ReconciliationRecord : TenantEntity
{
    public string Provider { get; set; } = string.Empty;
    public string ProviderEventId { get; set; } = string.Empty;
    public Guid? PaymentId { get; set; }
    public Guid? PaymentAttemptId { get; set; }
    public ReconciliationStatus Status { get; set; } = ReconciliationStatus.Mismatched;
    public string? DetailsJson { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public Guid? ResolvedByUserId { get; set; }
}

public sealed class Receipt : TenantEntity
{
    public Guid PaymentId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public DateTimeOffset IssuedAt { get; set; }
    public Guid IssuedByUserId { get; set; }
    public string SnapshotJson { get; set; } = "{}";
}

public sealed class Expense : TenantEntity
{
    public string Category { get; set; } = string.Empty;
    public string? Vendor { get; set; }
    public DateOnly ExpenseDate { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EGP";
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Recorded;
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
}
