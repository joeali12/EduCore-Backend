# Local synthetic load dataset

This optional seed creates relationship-rich, synthetic data in the disposable
local Docker PostgreSQL database for API exploration and future load-test
preparation. It is not a benchmark and it does not prove the 200 RPS release
gate.

## Apply

This is for the isolated local Docker database only. Before the first migration,
review and approve `docs/data-dictionary-draft.md`, then follow the first-run
schema and RLS steps in `docs/operations/local-docker.md`. The seed is separate
from the older `edu_core 2` database and the Excel import pipeline.

On Bash, run:

```bash
tools/performance/seed-local.sh --apply-local-synthetic-data
```

On Windows PowerShell, use the guarded equivalent:

```powershell
.\tools\performance\seed-local.ps1 -ApplyLocalSyntheticData
```

Both scripts check that the exact `educore-postgres` container uses
`postgres:17-alpine`, that the database is `educore`, and that the connection
uses the container's local Unix socket. They ask for the exact confirmation
phrase before writing. The SQL has independent database-side guards and a
duplicate-seed check. They abort if the expected local environment is absent.

The seed is intentionally one-time. It creates these local demo owners:

| Tenant | Login | Password |
| --- | --- | --- |
| Synthetic Load A | `load-owner-a@example.invalid` | `EduCoreLocalTest!2026` |
| Synthetic Load B | `load-owner-b@example.invalid` | `EduCoreLocalTest!2026` |

Use these credentials only against the local development stack. They are
synthetic accounts and must never be deployed or reused elsewhere.

## Dataset

- 2 tenants with 45,000 and 5,000 students.
- 1,000 groups and 50,000 enrollments.
- 4 sessions per group and 200,000 attendance records.
- 1 exam per group, 5 questions per exam, and 50,000 marks.
- 50,000 invoices and invoice lines; 25,000 synthetic completed cash payments
  and their allocations.

Names, email addresses, phone numbers, and references are generated test data.
No binary files are uploaded. The seed does not contact Paymob, AI, email, SMS,
or WhatsApp providers.

The current database keeps this dataset until the local database volume is
reset. The seed refuses a second run if either synthetic tenant already exists.
It intentionally does not provide a cleanup command that might delete unrelated
local development data.
