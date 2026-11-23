# ADR-012 - Backup, PITR, and recovery

- **Status:** Accepted for implementation (owner-approved 2026-10-27; production prerequisites in section 9.4)
- **Date:** 2026-10-27
- **Decision owner:** Project Owner (legal name not recorded in the repository)
- **Source authority:** Binding D8; provisional defaults 0.2; baseline section 15
- **Traceability:** lines 40, 44-63, 1106-1119, 1404, 1319-1342

## 1. Context

EduCore stores academic, attendance, financial, and audit data in PostgreSQL.
The source requires automated backups, point-in-time recovery (PITR), encryption,
access control, restore tests, and explicit recovery objectives. RPO and RTO are
not yet approved.

## 2. Decision

### Binding input (D8)

- Retention and deletion are data-type-specific and configurable per data type,
  not hard-coded (line 40).
- Backups require a clear expiry plus periodic restore tests (line 40).
- Deletion must cover files and derived copies where applicable (line 40).

### Provisional default (0.2, not legal advice)

- **Backups:** 35-day retention with automated expiry; a restore test at least
  quarterly (line 63). The source labels this a provisional engineering default,
  not a final legal/operational period (lines 44-46).

### Baseline (pending ADR approval)

Before production, define and approve (lines 1108-1118):

- **RPO:** maximum acceptable data loss, supported by PostgreSQL continuous WAL
  archiving/PITR.
- **RTO:** maximum acceptable time to restore service.
- Automated daily base backups plus continuous WAL archiving retention schedule.
- Encryption and access control for backups.
- Restore test frequency (automatically or manually restoring into an isolated
  environment to verify integrity).
- Who can initiate a restore.
- How external payment records are reconciled after restoration.
- How `platform.outbox_events` and `platform.background_jobs` are handled after
  PITR without duplicate external effects.
- Incident communication and escalation.
- A backup is not proven until restoration has been tested; keep backup access
  separate from routine application credentials (line 1119).

### Proposed recommendation (NOT approved)

None. The source defines the requirements; RPO/RTO and ownership are open.

## 3. Consequences

- PITR provides fine-grained recovery but requires continuous WAL archiving,
  storage, and operational discipline.
- A 35-day backup retention window means deleted data may remain in backups until
  expiry; this must be consistent with retention/legal obligations.
- Restore tests consume environments and operator time; quarterly is only a
  provisional default.
- Restoring a database can replay outbox events or jobs, causing duplicate
  external effects unless handlers are idempotent and post-restore reconciliation
  is defined.
- Backup encryption keys become a recovery dependency; losing them loses the
  backups.

## 4. Alternatives considered

The source does not record alternatives (for example logical dumps versus PITR,
or cross-region copies). This ADR does not invent them.

**TBD:** record the actual alternatives and rationale before acceptance.

## 5. Open decisions / TBD (blocking)

| ID | Open item | Exact clarification needed |
|---|---|---|
| 012-A | RPO | What maximum data loss is acceptable, and does it require synchronous replication or only WAL/PITR? Section 21 item 9 is open (line 1404). |
| 012-B | RTO | What maximum restore time is acceptable for each environment/service? |
| 012-C | Backup retention | Is the 35-day provisional default approved for production, or must it be set after legal/accounting review? |
| 012-D | Restore test frequency | Line 63 says "at least quarterly"; line 1113 says the frequency must be defined/approved. Which governs? |
| 012-E | Restore authority | Who can initiate a restore, under what approval, and how is it audited? |
| 012-F | Isolated restore environment | Where are restore tests performed, and how is production data protected there? |
| 012-G | PITR/outbox/jobs | How are outbox events and background jobs handled after PITR to avoid duplicate external effects (line 1116)? |
| 012-H | Payment reconciliation | What is the procedure for reconciling external payment records after restore (line 1115)? |
| 012-I | Backup access | Which roles/accounts can read backups, and how is access separated from the application role (line 1119)? |
| 012-J | Encryption/key management | Which encryption mechanism and key-management service are approved? Hosting is open. |
| 012-K | Offsite/cross-region | Are backups replicated offsite or cross-region, and does data residency constrain this? |
| 012-L | Monitoring/alerts | Which backup failures/age thresholds alert, and to whom? |
| 012-M | RLS/roles restoration | How are database roles, grants, and RLS policies restored and verified? |
| 012-N | Schema/migration compatibility | How is a restore reconciled with the application/migration version? |
| 012-O | Legal hold | How are backups excluded from expiry under a legal hold? See ADR-004 and ADR-007. |
| 012-P | Tenant termination | How does tenant deletion interact with backup retention (deleted tenant data may persist in backups until expiry)? |

## 6. Security and operational impact

- Backups contain the full tenant dataset; encryption and least-privilege access
  are mandatory.
- Restore tests are the only proof of recoverability; an untested backup is not a
  control.
- PITR can reintroduce deleted data or replay events; retention, legal hold, and
  idempotency must be considered together.
- Backup keys and restore credentials must be separated from routine application
  credentials.
- Incident communication and escalation ownership are required before
  production.

## 7. Review trigger

Revisit this ADR if:

- RPO/RTO or availability targets are approved.
- A hosting/managed PostgreSQL provider is selected.
- A restore test fails or reveals data loss.
- Retention/legal-hold obligations change.
- PITR causes duplicate external effects.
- Cross-region/data-residency requirements change.

## 8. Traceability

- Binding D8: line 40.
- Provisional retention defaults: lines 44-63.
- Backup/recovery requirements: lines 1106-1119.
- Open availability target: line 1404.
- ADR requirement: lines 1319-1342.
## 9. Owner acceptance record — 2026-10-27

**Status:** Accepted for implementation by the Project Owner on 2026-10-27.
**Approval record:** `OWNER-DECISION-ADDENDUM-2026-10-27.md` sections 6 and 7.
Sections 1-8 above are preserved.

### 9.1 Existing architecture text

D8 requires configurable, data-type-specific retention, no automatic financial
deletion, and configurable audit retention. PostgreSQL PITR is required, with a
defined RPO/RTO, restore rehearsals, isolated restore, backup access control, and
no duplicate external side effects after restore. Section 2 above is unchanged.

### 9.2 Owner-approved clarifications

- RPO <= 15 minutes; RTO <= 4 hours; 99.5% monthly availability objective;
  35-day backup retention.
- Restore into isolation first; record authorizer and evidence; prevent replay of
  external effects; reconcile payments before resuming jobs.
- Ordinary data retention is one complete academic year plus two months after
  year end; financial/accounting records use a distinct class and are not
  auto-deleted pending legal review.
- 24-month audit default; 30-day AI raw payloads; 7-day idempotency; 30-day
  session retention.

### 9.3 Implementation details

| Open item | Disposition |
|---|---|
| 012-A | RPO <= 15 minutes via WAL/PITR; synchronous replication is not required initially. |
| 012-B | RTO <= 4 hours for production; non-production targets may be shorter. |
| 012-C | 35-day backup retention, subject to legal review for financial data. |
| 012-D | Restore exercise at least quarterly; the stricter reading governs. |
| 012-E | Platform operations authorizer plus Project Owner approval; evidence stored with the incident/restore record. |
| 012-F | Restore to an isolated AWS account/VPC or isolated database; no production credentials or live provider endpoints. |
| 012-G | A restore flag pauses outbox publishers and job workers; replay requires reconciliation and explicit resumption. |
| 012-H | Paymob settlement/status is reconciled against restored payment attempts and provider records before resumption. |
| 012-I | Backups are accessible only to the platform backup role; not to the application role. |
| 012-J | AWS KMS encryption at rest; TLS in transit. |
| 012-K | Same-region backups initially; cross-region replication deferred. |
| 012-L | Alerts on backup failure, missed backup, and age threshold; routing requires ops ownership. |
| 012-M | Roles/grants/RLS are restored from migration artifacts and verified before application start. |
| 012-N | The restore records the application/migration version; incompatible restores are not brought online. |
| 012-O | Legal holds block retention deletion; backup expiry interactions require legal review. |
| 012-P | Tenant termination leaves backup copies until expiry in the MVP; deletion propagation is documented, not automated. |

### 9.4 Remaining TBD / external prerequisites

- AWS RDS, KMS, backup vault, isolated restore account, and cost authorization
  are not present.
- No restore exercise, PITR test, or payment reconciliation drill has been run.
- Legal review of retention, legal holds, and tenant termination is pending.

### 9.5 Acceptance effect

Accepted for implementation. Recovery objectives are targets, not demonstrated
capabilities.
