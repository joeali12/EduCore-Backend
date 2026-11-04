# Local synthetic load dataset

This optional seed creates relationship-rich, synthetic data in the disposable
local Docker PostgreSQL database for API exploration and future load-test
preparation. It is not a benchmark and it does not prove the 200 RPS release
gate.

## Apply

Start the local stack first, then run:

```bash
tools/performance/seed-local.sh --apply-local-synthetic-data
```

The script checks that the exact `educore-postgres` container uses
`postgres:17-alpine`, that the database is `educore`, and that the connection
uses the container's local Unix socket. It then asks for the exact confirmation
phrase. The SQL has independent database-side guards and a duplicate-seed check.
It aborts if the expected local environment is not present.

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
