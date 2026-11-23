# Tenant Isolation Incident Runbook

**Trigger:** Any suspected cross-tenant read/write, missing RLS policy, exposed
print token, leaked export, or authorization bypass.

## Immediate containment

1. Open a security incident and record the UTC time, reporter, affected tenant
   range, and evidence location. Limit access to the incident channel.
2. If an endpoint is actively leaking, disable that route or scale the API down.
   Preserve logs and the database; do not "clean up" evidence.
3. Revoke affected sessions:
   - Update the affected membership `permissions_version` (the next request
     rejects the old session).
   - Revoke sessions directly in `identity.sessions` if immediate global logout
     is required.
   - Rotate the cookie signing/session secret if session token theft is possible.
4. If a print token may be enumerated, rotate the affected exam print
   assignments. This invalidates older printed copies by design.
5. If a provider webhook is implicated, disable that provider's live mode and
   keep the queue paused until verification is restored.

## Investigation

- Query `platform.audit_logs` for the affected tenant IDs and time window.
  Remember that audit rows are immutable and may contain redacted payloads.
- Compare the deployed policy file with `db/rls.sql`; verify `relrowsecurity`
  and `relforcerowsecurity` on every tenant table.
- Check the runtime connection string's role. A superuser or table owner is a
  critical misconfiguration.
- Review application authorization filters and the `ICurrentPrincipal` checks
  in addition to RLS.
- Determine the exact data classes exposed: identity, student/guardian, exam,
  finance, files, or AI payloads.
- Check object-storage keys and signed URL logs for file exposure.
- Check outbox/job payloads for copied tenant data.

## Notification and remediation

- Notify the project owner and the data-protection/legal contact. External
  notification duties require qualified local advice; this runbook does not give
  legal advice.
- Remove the root cause, add an explicit regression check to the authorized test
  suite, and repeat the RLS verification procedure.
- Rotate database/provider secrets that could have been exposed.
- Record the final scope, affected tenants, data classes, duration, and
  corrective actions in the incident record.

## Do not

- Do not patch production RLS ad hoc without a reviewed migration and the
  `db/rls.sql` update.
- Do not grant `BYPASSRLS` or use the migration role to "fix" an incident.
- Do not delete audit logs, payment records, or backups.
