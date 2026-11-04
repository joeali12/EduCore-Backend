# Report exports

Payment and student workbook exports run as tenant-scoped background jobs.
Requests are audited and return an export ID. Poll
`GET /api/v1/reports/exports/{id}` for payment reports or
`GET /api/v1/students/exports/{id}` for student data until the status is
`Succeeded`. The response then contains a short-lived signed URL.

- Payment exports report `GrossAmount`, `ReversedAmount`, and the net retained
  `Amount` after reversals. The net amount is the collected value; gross and
  reversal columns are audit context and must not be added together.
- Export files use private object storage under a tenant-specific key. No
  public object ACL or database binary storage is used.
- Download URLs expire after 10 minutes. Export objects expire after 24 hours;
  a queued worker deletion removes them from storage.
- `Failed` or `DeadLettered` indicates export generation failed. Use the job ID
  to correlate worker telemetry; the API does not expose provider exception
  text.
- Exports are audited when requested and when a download URL is issued. Student
  exports contain guardian contact details and should be handled as sensitive
  personal data. Do not copy signed URLs into support tickets or logs.
- If storage is unavailable, the API refuses export requests. If storage fails
  during generation or deletion, the worker retries and eventually
  dead-letters the job for operator review.
