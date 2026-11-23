# EduCore local frontend test harness

Developer-only static UI for exercising the existing EduCore API with synthetic
data. It is not a production product UI.

## Prerequisites

1. Local API reachable (Compose `http://localhost:8082` or `dotnet run` on
   `http://localhost:5152`).
2. A teacher/owner account in an active tenant. Platform provisioning and
   invitation acceptance are out of band for this harness. The synthetic
   `teacher@educore.test` / `Frontend-Test-12` account exists only in the
   already-provisioned local Compose database; a fresh database does not seed it.
   Leave the optional Tenant ID blank to use the account's default tenant. If
   supplied, it must be the tenant UUID, not its slug.
3. Browser origin `http://localhost:5173` (matches Development CORS).

## Start

From the repository root (API already running):

Prefer the `localhost` hostname so cookies and CORS match Development settings:

```bash
cd frontend-test
python3 -m http.server 5173 --bind 127.0.0.1
```

Open `http://localhost:5173/` (not a different host/port).

Set the API base URL in the page header if you are not using the Compose default
`http://localhost:8082`. For `dotnet run` use `http://localhost:5152`.

## Notes

- Cookies and CSRF (`educore.sid`, `educore.csrf`, header `X-CSRF-Token`) are
  required by the API. The page uses `credentials: 'include'`.
- Payments marked **TEST ONLY** use cash or the in-process `FakePayment`
  webhook. Never point this UI at Live Paymob credentials.
- Use reserved `.test` emails only.
