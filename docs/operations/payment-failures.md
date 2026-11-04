# Payment Failure and Reconciliation Runbook

**Principle:** Only a verified provider event or a verified manual provider
statement may change a payment to completed. Do not edit invoice balances
directly. Financial records are append-only; use reversals/refunds.

## Webhook signature failure

1. The endpoint returns rejected/4xx without processing. Confirm the HMAC secret
   in the approved secret store matches the Paymob account configuration.
2. Check that the raw request body is forwarded unchanged by the load balancer
   or proxy. Re-serializing the JSON invalidates the HMAC.
3. Do not disable HMAC verification to "unblock" a payment. Use the provider
   dashboard to inspect the event and reconcile manually through the approved
   process.
4. Record the incident and rotate the HMAC secret if compromise is suspected.

## Amount or currency mismatch

- The webhook is recorded as `Mismatched` in
  `finance.reconciliation_records`; the payment is not marked paid.
- Compare the provider order, amount, and currency with the original attempt.
- If the provider confirms a different amount, escalate to finance/owner. A
  corrected payment must be a new/reconciled operation with an audit trail, not
  a silent edit.

## Duplicate webhook

- Duplicate provider event IDs are idempotent. Confirm the reconciliation record
  exists and no second allocation was applied.
- If a duplicate caused a double application, do not delete the payment. Create
  an immutable reversal and reconcile the provider settlement.

## Stuck pending payment

1. An authorized tenant finance user can request an authenticated provider
   status check with `POST /api/v1/payments/attempts/{attemptId}/reconcile`.
   This checks only the active tenant's attempt; it does not accept a client
   supplied provider status.
2. A `Pending` result is recorded as a reconciliation row and leaves payment,
   allocation, and invoice balances unchanged. Retry later according to the
   operator's reconciliation schedule.
3. A terminal provider result is processed through the same row-locking,
   allocation-integrity, amount/currency, reversal, and idempotency checks as a
   verified webhook. A paid result with mismatched data or unsafe allocations is
   recorded for review and does not credit invoices.
4. The reconciliation endpoint does not mark a payment failed from a pending or
   unknown provider response. A terminal provider failure is reconciled through
   the same accounting event path and leaves invoice balances unchanged.
5. Never mark paid based only on a browser redirect, screenshot, or customer
   message.

## Refunds and reversals

- Use the reversal/refund service. The original payment and invoice remain.
- `POST /api/v1/payments/{id}/reverse` requires an explicit `Idempotency-Key`
  header. A repeated key with the same request replays the stored response. A
  key reused for a different request is rejected, and an expired or cleaned-up
  idempotency record fails closed instead of creating a second reversal.
- The key is stored on the reversal row, so a retry after the seven-day
  idempotency record is removed still cannot create an unsafe duplicate.
- Allocate reversal amounts explicitly and preserve the audit trail. Partial
  reversals record one lineage row per allocation.
- Confirm provider settlement and receipt behavior with finance. Refund timing is
  a provider/bank matter, not an API success response.

## Escalation

- Notify the project owner/finance contact for any unmatched amount, suspected
  fraud, or customer-impacting outage.
- Preserve logs, provider event IDs, and reconciliation rows. Do not delete
  financial records or audit logs.

## Scheduled reconciliation

- The worker checks for pending Paymob attempts every 15 minutes when the
  configured payment provider is available. It enqueues tenant-scoped,
  idempotent checks in batches of at most 1,000 attempts per sweep.
- A provider-reported pending/unknown status leaves the payment and invoice
  balances unchanged. The attempt is eligible for a later sweep.
- Failed jobs retry with the shared worker backoff and eventually become
  dead-lettered. Operators should inspect provider status and reconciliation
  records before replaying any job; replay must preserve the payment invariants.
- After a restore, keep workers paused until payment state is reconciled as
  described in the restore runbook.
