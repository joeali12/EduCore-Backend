# DEMO 1 — experimental layered API + AI

This worktree is an **experimental copy**. The original repo at
`../EduCore-Backend` must stay untouched.

## Layout

```text
Request (EduCore.Contracts) → Routes → Validation → Controller → Service
```

- Features live under `src/EduCore.Api/Features/{Module}/`
- Cron jobs: `src/EduCore.Infrastructure/CronJobs`
- Background jobs: existing `BackgroundJobProcessor` via `workers/EduCore.Worker`
- Error monitoring: `ErrorMonitoringMiddleware` + `ErrorMetrics`

## Hybrid auth (A3)

Cookie BFF remains the website path. Optional Bearer JWT for API clients:

| Item | Value |
| --- | --- |
| Cookie | `educore.sid` — **HttpOnly**, **SameSite=Lax**, Path=/ (`Secure` only on HTTPS/Production) |
| CSRF | `educore.csrf` + `X-CSRF-Token` on unsafe cookie requests |
| JWT issue | `POST /api/v1/auth/token` |
| JWT refresh | `POST /api/v1/auth/refresh` (default TTL **1 minute**) |
| Logout | `POST /api/v1/auth/logout` — revokes session + refresh family + **denylists access jti** |
| Schema | `identity.refresh_tokens`, `identity.access_token_denials` |

Config (compose): `Auth__JwtEnabled`, `Auth__AccessSecret`, `Auth__RefreshTokenMinutes=1`, `Auth__AccessTokenMinutes=5`.

### Verified locally

- Website cookie login → `Set-Cookie: … samesite=lax; httponly` → logout → session **401**
- Bearer token → `/auth/session` **200** → logout → access **401**, refresh **400**

**Integration handoff for FE + DB:** [`demos/share/`](demos/share/)  
(`README.md` + UI demo HTML/zip + `HANDOFF-DATABASE.md`).  
New frontend integrates against `src/EduCore.Contracts` + `src/EduCore.Api/Features/` + auth above — no in-repo frontend harness.

**AI** is part of this backend (S2S / providers / quota); see AI sections below.

## 5k finance / attendance (B2 — .NET)

Seed: [`db/demo1-5k-finance-seed.sql`](db/demo1-5k-finance-seed.sql)

| Metric | Count |
| --- | --- |
| Students (tenant Load B) | **5000** |
| Invoices Issued (unpaid) | 2500 |
| Invoices Paid | 2500 |
| Attendance Present / Absent | 2500 / 2500 |

Teacher login (JWT or cookie):

- Email: `load-owner-b@example.invalid`
- Password: `EduCoreLocalTest!2026`
- Tenant: `22222222-2222-4222-8222-222222222221`

Then `GET /api/v1/invoices` (status Issued vs Paid) and attendance session lists.

## Book + quiz/hints (B2 ownership split)

| Concern | Owner |
| --- | --- |
| Teacher AI exam **draft** (queue/review/approve) | **.NET** `AiService` → worker → `HttpAiProvider` |
| Grounded generation (`sourceMaterial`) | S2S to `educore-ai-service` `POST /api/ai/exams/generate` |
| Student **quiz** + **hint** coach chat | **AI service only** (`/chat` `mode=hint`, `/student/exams/.../hint`) — not on .NET |

- In-repo AI: `educore-ai-service/` on `version-1` (compose service `ai` on `:8000`).
- .NET `CreateAiExamRequest.SourceMaterial` is **required** and forwarded S2S.
- Grounded exam smoke: topic **My Digital Footprint**, model `qwen3-vl:2b-instruct-q4_K_M`.
- Shared key: `AiService__InternalApiKey` = `INTERNAL_API_KEY` = `educore_ai_local_only`.

## AI S2S

`docker compose up --build -d` starts Postgres, API, and worker. Run
`educore-ai-service` on the host (`:8000`). Ollama stays on `:11434`.

## Smoke results (local)

| Check | Result |
| --- | --- |
| Original repo untouched | Yes |
| Docker API `:8082` / worker / postgres | Up |
| Cookie HttpOnly + SameSite=Lax | Verified |
| Cookie logout kills session | Verified (401) |
| JWT access + refresh~1m + logout denylist | Verified (access 401 after logout) |
| AI job E2E `.NET → worker → AI → ai_jobs` | Completed earlier |
| 5000 students + pay/attendance split | Seeded + invoice list OK |
| Ministry Prep2 English book exam | Generated via S2S + `sourceMaterial` |
