# Operational retention

The worker schedules one global operational cleanup job per UTC day. It removes
expired or revoked sessions after 30 days, terminal background jobs after 30
days, published/failed outbox rows after 30 days, and idempotency records after
their configured expiry. Deletes are processed in batches of 1,000 rows per
table; a continuation job is queued when a batch is full. Pending/running jobs
and pending outbox events are retained. Worker RLS grants access only to expired
idempotency rows; normal tenant idempotency reads and writes remain tenant-scoped.

Payment report and student export artifacts are deleted 24 hours after request.
Signed download URLs last 10 minutes. The cleanup worker retries object-storage
deletion failures and dead-letters exhausted jobs.

Ordinary tenant data follows the tenant's academic-year retention policy plus
the approved two-month period. Run the retention API in dry-run mode, review the
affected counts, and confirm legal holds before applying deletion. Financial
records, payment allocations, receipts, reconciliation records, and audit
evidence are not automatically deleted by these jobs. Qualified local legal
and accounting review is required before enabling tenant-data deletion in
production.

For a cleanup backlog, inspect queued job age and dead letters using the
platform operations workflow. Do not manually delete outbox, payment, audit, or
tenant data to clear a backlog.
