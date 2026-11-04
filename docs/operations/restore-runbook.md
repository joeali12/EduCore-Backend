# Backup and Restore Runbook

**Objectives:** RPO at most 15 minutes, RTO at most 4 hours, 35-day backup
retention. These are owner-approved objectives, not measured results.
**Scope:** Managed PostgreSQL, the API, and the worker. No restore has been
performed as part of this implementation.

## Preconditions

- A production backup/PITR policy exists and has been verified by the platform
  owner. A backup is not considered valid until an isolated restore exercise
  succeeds.
- The on-call engineer has access to the AWS console/CLI, the incident channel,
  and the approved secret store. Do not paste secrets or personal data into the
  incident channel.
- Know the last known-good UTC timestamp before the incident.

## Restore procedure

1. **Declare and contain.** Open an incident, record the UTC start time, and
   stop API traffic through the load balancer if data integrity is uncertain.
2. **Pause background work.** Scale the worker service to zero. Do not let it
   publish outbox events or send notifications against a database being
   restored. Record the pause time.
3. **Preserve evidence.** Snapshot relevant logs, CloudWatch metrics, provider
   webhook IDs, and the audit trail. Do not delete the damaged cluster or its
   automated backups.
4. **Choose the restore point.** Use the latest PITR timestamp that precedes the
   damage and is consistent with provider payment events. Document the exact
   timestamp and reason.
5. **Restore to a new isolated instance.** Never overwrite the only copy. Set
   the same PostgreSQL major version and required extensions. Apply the approved
   parameter group and encryption settings.
6. **Validate schema and RLS.** Confirm the EF migration history, `db/rls.sql`
   policies, runtime-role attributes, and forced RLS on tenant tables. Confirm
   the API connection uses `educore_app`, not a table owner or superuser.
7. **Reconcile finance.** For the interval between the restore point and the
   incident:
   - Fetch provider payment status/events from Paymob using provider IDs.
   - Compare with `finance.payment_attempts`, `finance.payments`,
     `finance.reconciliation_records`, and invoice balances.
   - Repeat verified webhook processing idempotently. Never mark a payment paid
     from a screenshot or verbal claim.
   - Record every manual reconciliation in the reconciliation table and audit
     log. Escalate any mismatch to finance/legal review.
8. **Resume outbox/jobs.** Point the worker at the restored database, confirm the
   runtime role, and start it with a reduced concurrency/single instance until
   the queue is inspected. Watch for duplicate notifications and payment events.
9. **Verify tenant isolation.** Run the approved cross-tenant checks and a
   read-only smoke test for at least two tenants. Do not enable writes until the
   RLS verification passes.
10. **Resume traffic.** Re-enable the load balancer, monitor error rate, p95/p99
    latency, database connections, deadlocks, and queue depth.
11. **Post-incident.** Record actual RPO/RTO, data loss, reconciliation results,
    notification duplication, and corrective actions. Update this runbook after
    every exercise.

## Restore exercise log

| Date | Environment | Backup/PITR point | Restore duration | RPO observed | RTO observed | Result |
|---|---|---|---|---|---|---|
| _Not yet performed_ | | | | | | |

An empty log is intentional: the implementation has not created or restored any
cloud resource, and no restore evidence is being claimed.
