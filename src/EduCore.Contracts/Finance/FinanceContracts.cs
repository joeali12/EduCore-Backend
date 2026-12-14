namespace EduCore.Contracts.Finance;

public sealed record InvoiceLineRequest(string Description, decimal Quantity, decimal UnitAmount);

public sealed record CreateInvoiceRequest(
    Guid StudentId,
    Guid? GroupId,
    DateOnly IssueDate,
    DateOnly DueDate,
    IReadOnlyList<InvoiceLineRequest> Lines,
    string? Notes);

public sealed record InvoiceLineResponse(Guid Id, string Description, decimal Quantity, decimal UnitAmount, decimal LineAmount);

public sealed record InvoiceResponse(
    Guid Id,
    string Number,
    Guid? StudentId,
    string? StudentName,
    DateOnly IssueDate,
    DateOnly DueDate,
    string Currency,
    decimal Subtotal,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal Balance,
    string Status,
    bool IsOverdue,
    IReadOnlyList<InvoiceLineResponse> Lines);

public sealed record AllocationRequest(Guid InvoiceId, decimal Amount);

public sealed record CreatePaymentRequest(
    Guid StudentId,
    decimal Amount,
    string Method,
    IReadOnlyList<AllocationRequest> Allocations,
    string? Notes,
    string? Provider = null,
    string? ProviderReference = null);

/// <summary>
/// F6-style monthly collect: issue/find invoice, take cash payment, optionally queue a guardian message.
/// Owner/Secretary only (not center Teacher).
/// </summary>
public sealed record F6CollectRequest(
    Guid StudentId,
    Guid? GroupId,
    decimal Amount,
    DateOnly BillingMonth,
    bool SendParentMessage = false,
    string Channel = "WhatsApp",
    string? Notes = null,
    string BillingKind = "Monthly");

public sealed record F6CollectResponse(
    Guid InvoiceId,
    Guid PaymentId,
    Guid? NotificationId,
    Guid? OperationalSignalId,
    string Status);

public sealed record PaymentResponse(
    Guid Id,
    string Number,
    Guid StudentId,
    string StudentName,
    decimal Amount,
    string Currency,
    string Method,
    string Source,
    string Status,
    DateTimeOffset? PaidAt,
    IReadOnlyList<AllocationResponse> Allocations,
    string? CheckoutUrl = null,
    DateTimeOffset? CheckoutExpiresAt = null);

public sealed record AllocationResponse(Guid InvoiceId, string InvoiceNumber, decimal Amount);

public sealed record ReversePaymentRequest(string Type, decimal Amount, string Reason, string? ProviderReference);

public sealed record ReceiptResponse(Guid Id, string ReceiptNumber, Guid PaymentId, DateTimeOffset IssuedAt, string SnapshotJson);

public sealed record CreateExpenseRequest(string Category, string? Vendor, DateOnly ExpenseDate, decimal Amount, string? Notes);

public sealed record ExpenseResponse(Guid Id, string Category, string? Vendor, DateOnly ExpenseDate, decimal Amount, string Currency, string Status, string? Notes);

public sealed record ReconciliationRequest(Guid? PaymentId, Guid? PaymentAttemptId, string Provider, string ProviderEventId, string Status, string? DetailsJson);

public sealed record ReconciliationResponse(Guid Id, string Provider, string ProviderEventId, string Status, Guid? PaymentId, string? DetailsJson, DateTimeOffset? ResolvedAt);

public sealed record WebhookProcessingResponse(bool Processed, string Status, Guid? PaymentId, string? Message);
