# Local Docker development

This compose stack runs the EduCore API, worker, PostgreSQL 17, and private
S3-compatible local file storage (Moto). Its credentials and data are local
development only. No real payment, email, SMS, WhatsApp, or AI provider is
called. Message providers use sandbox adapters that log only. AI stays disabled.
Payments use the in-process `FakePaymentProvider` when Paymob credentials are
absent under `Providers__Mode=Sandbox`; that adapter never contacts Paymob or
charges a card.

PostgreSQL is published on `127.0.0.1:5435` by default for host tools. Set
`EDUCORE_POSTGRES_HOST_PORT` to another free local port if needed; containers
continue to connect to `postgres:5432` on the compose network.

## First run

1. From the repository root, apply migrations and then the database roles/RLS
   policies to the disposable local database (run these as two separate steps):

   ```sh
   docker compose --profile setup run --rm migrate
   docker compose --profile setup run --rm --no-deps configure-db
   ```

   Schema changes run as `educore_migrator`; API and worker connect only as the
   restricted `educore_app` role. The API does not apply migrations on startup.
2. Start the complete application stack:

   ```sh
   docker compose up --build -d
   ```
3. Check readiness and the worker/API logs:

   ```sh
   curl --fail http://localhost:8082/health/ready
   docker compose ps
   docker compose logs --tail=100 api worker
   ```

4. Optional local HTTPS staging (Caddy on `:8443`):

   ```sh
   docker compose -f docker-compose.yml -f docker-compose.https.yml --profile https up --build -d
   curl -k --fail https://localhost:8443/health/ready
   ```

   Details: [local-https-staging.md](./local-https-staging.md).

The development OpenAPI document is available at
`http://localhost:8082/openapi/v1.json`. The Moto S3-compatible endpoint is
available at `http://localhost:9000`; it is an in-memory mock and is not a
production storage service.

## Frontend smoke checklist (synthetic data only)

Use reserved `.test` emails and fixture phone numbers. Do not use real student
data or live Paymob credentials.

1. Platform-provision a tenant (or seed via integration fixtures), accept the
   invitation, then `POST /api/v1/auth/login` and read CSRF from
   `GET /api/v1/auth/csrf`.
2. Create a group and students, enroll, create a class session, upsert attendance.
3. Create, approve, and grade an exam; create print assignments and resolve the
   QR token from `GET /api/v1/print/exams/{token}`.
4. Create an invoice; record a cash payment or an online checkout. For online
   completion against the fake provider, post a signed webhook to
   `/api/v1/payment-webhooks/FakePayment`.
5. Read `/api/v1/reports/dashboard` and payment report endpoints.

Environment names used by the local stack (values stay in compose or Development
settings; do not commit secrets): `Platform__ConnectionString`,
`Platform__PublicApiBaseUrl`, `Auth__PublicWebBaseUrl`, `Providers__Mode`,
`Providers__S3__Bucket`, `Providers__S3__ServiceUrl`,
`Providers__S3__AccessKeyId`, `Providers__S3__SecretAccessKey`,
`Providers__S3__ForcePathStyle`, `Cors__AllowedOrigins`.

## Stop and reset

Stop containers while retaining local database data with `docker compose down`.
The local S3 mock is in-memory, so uploaded objects disappear when its container
stops. To erase the disposable database and start fresh, run
`docker compose down --volumes`. Do not use the volume-removal command if you
need to keep local work.

## Synthetic performance data

The committed performance plan requires 50,000 synthetic students, relational
records, multiple tenants, and a measured 200-RPS run. The optional guarded seed
in `tools/performance/seed-local.sql` creates that local dataset after the
database schema and RLS setup is complete. Run it with
`tools/performance/seed-local.sh --apply-local-synthetic-data` on Bash or
`tools/performance/seed-local.ps1 -ApplyLocalSyntheticData` on Windows
PowerShell. Both require the expected local container and an explicit typed
confirmation. The seed does not claim that the performance gate has passed.
Use reserved `.invalid` email addresses and fixture phone numbers. Never load
real student data, send messages, or call live payment/AI providers during load
testing.

The API currently has no dedicated bulk synthetic-data generator. Use the
existing isolated integration-test fixtures for relational test data; add a
separate opt-in load-data tool before creating a 50,000-row local dataset. That
tool must be disabled by default and must refuse to run against Production.
