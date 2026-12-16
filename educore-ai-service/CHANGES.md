# CHANGES — Backend↔AI exam-generation contract fix

Scope: AI repository only. The Backend repository is **unchanged** (verified with `diff -rq` against the original zip: identical).
No Alembic migrations or new dependencies were needed (`pyproject.toml` untouched).

## Modified / new files
| File | Type | Change |
|---|---|---|
| `educore/api/s2s.py` | NEW | `POST /api/ai/exams/generate`, matching Backend `HttpAiProvider.GenerateExamAsync`. Checks `X-Internal-API-Key` (constant-time compare); 503 `S2S_DISABLED` if `INTERNAL_API_KEY` unset (fail closed); 401 on bad key; 422 `SOURCE_MATERIAL_REQUIRED` if `sourceMaterial` empty (no ungrounded exams); calls existing `generate_assessment(request, 4096, source)` in a threadpool; returns `{json, model, promptTokens, completionTokens, costUsd}` where `json` = `{title, instructions, questions:[{text, marks, answerKey}]}`. Errors use `{error_code, message}` (what the Backend parses). Usage fields are 0 (local generator reports none). |
| `educore/main.py` | MOD | Imports and includes the s2s router. |
| `educore/config.py` | MOD | Adds `INTERNAL_API_KEY: str = ""`. |
| `.env.example` | MOD | Adds `INTERNAL_API_KEY=` template (no secret). Must equal Backend `AiService__InternalApiKey` (compose uses `educore_ai_local_only`). |
| `tests/test_s2s_exam_contract.py` | NEW | 4 regression tests (see below). |

## Root causes
1. (P0, runtime-reproduced) AI service lacked the endpoint the Backend calls -> 404 for every teacher exam draft. Before fix: TestClient POST returned `404 {"detail":"Not Found"}`.
2. (P1, source-verified only) Backend never sends uploaded files to the AI service: `BackgroundJobProcessor` handles only `ai.exam.generate`, `notification.send`, `subscription.evaluate`, `platform.retention.cleanup`, `file.retention.delete`; `IAiProvider` has only `GenerateExamAsync`. **NOT fixed** (cross-service design; C# cannot be built here).

## Commands executed and actual results
Environment: Python 3.13 venv, `pip install -e ".[dev]"` + `streamlit sympy sseclient-py`.

| Command | Result |
|---|---|
| Contract probe (TestClient, pre-fix) POST `/api/ai/exams/generate` | **404** (reproduced), `/api/health` 200 |
| `pytest tests/test_s2s_exam_contract.py -q` | **4 passed** |
| `pytest tests/test_assessment_generation_refactor.py tests/test_teacher_model_fixes.py educore -q` | **52 passed, 1 skipped** |

## Status legend
- PASSED (executed, real code): the 4 s2s tests' auth/fail-closed/422 checks; the 52 existing tests.
- STUBBED: `test_endpoint_exists_and_matches_backend_shape` replaces `generate_assessment` with a fake (no LLM call). It verifies routing, auth, payload mapping and response schema only.
- NOT EXECUTED: .NET Backend build/tests/runtime; Docker, PostgreSQL+pgvector, RabbitMQ, Redis, Celery; embedding model (Hugging Face blocked); any LLM/Ollama; canary upload->ingest->retrieve; student AI; teacher RAG; negative-grounding test; `tests/test_full.py`, `tests/test_rag_pipeline.py`, `tests/test_models_report.py` (need live infra).

## Unverified suspicions
- `generator._one_batch` truncates source material to 3000 chars.
- AI routes have no authentication (project/user IDs are query params).
- `RETRIEVAL_TOP_K=3`, chunk size 500, English-oriented `all-MiniLM-L6-v2` (Arabic risk); response caches may serve stale answers.

## Run
Set `INTERNAL_API_KEY` in the AI `.env` equal to the Backend key, start per README, then `pytest tests/test_s2s_exam_contract.py`.


---
# Phase 2 — Internal file-ingestion API (AI side only)

Backend repository: **unchanged**. Backend→AI ingestion is **NOT working end-to-end** until the Backend implements the client/job in `docs/BACKEND_INGESTION_CONTRACT.md` and the canary test passes.
No embedding model, chunking, retrieval threshold or prompt was changed. No new dependencies.

| File | Type | Change |
|---|---|---|
| `educore/api/internal_auth.py` | NEW | Shared `INTERNAL_API_KEY` check (constant-time, fail closed) + `InternalApiError` (`{error_code,message,details}`). |
| `educore/api/internal_ingestion.py` | NEW | `POST/GET/DELETE /api/internal/ingestions[...]`; all routes require the key. Reuses `process_document_task.delay`. |
| `educore/services/internal_ingestion_service.py` | NEW | Validation (metadata, MIME/ext, magic bytes, size, sha256), tenant-scoped lookups, project/user mapping, idempotency, retry re-queue, sanitized status, delete. |
| `educore/api/s2s.py` | MOD | Now uses shared key check (behaviour unchanged; exam tests still pass). |
| `educore/main.py` | MOD | Registers internal router + `InternalApiError` handler. |
| `educore/database/models.py` | MOD | `projects.external_tenant_id/external_course_id` (+unique); `documents.external_tenant_id/external_file_id/idempotency_key/content_sha256/mime_type/source_metadata` (+2 uniques). Nullable: existing rows/flows unaffected. |
| `alembic/versions/004_external_ingestion.py` | NEW | Migration for the above (upgrade + downgrade). |
| `tests/test_internal_ingestion.py` | NEW | 27 tests. |
| `docs/BACKEND_INGESTION_CONTRACT.md` | NEW | Contract + Backend instructions. |

## Commands and actual results
| Command | Result |
|---|---|
| `pytest tests/test_internal_ingestion.py -q` | 27 passed |
| Mutation check (tenant filter removed from `_by_file`) | `test_tenant_isolation` FAILED as expected; restored → 27 passed |
| Migration check on local PostgreSQL 16 (`scripts/check_migration_004.py`, needs a local DB `mig`: pre-004 schema from original models → 004 upgrade → downgrade → upgrade) | all steps OK (vector column substituted by `float8[]`) |
| Full run (see bottom of this file) | see below |

## Mocked / substituted (executed, but not against the real thing)
- DB = SQLite (aiosqlite/sqlite3), not PostgreSQL+pgvector. Postgres-specific SQL (`search_similar`, pgvector `<=>`) is not exercised.
- Celery broker: `process_document_task.delay` is a MagicMock (no RabbitMQ/Redis/worker). The task body itself runs in-process for real (extractor + chunker).
- Embeddings: fixed fake 384-d vectors (no sentence-transformers model).
- Migration 004 verified on real Postgres but with a non-pgvector column type for the vector column; migrations 001–003 were not run (need the pgvector extension).

## Not executed
Backend (.NET) anything; real embedding model; real retrieval over ingested internal documents; student/teacher AI answers over them; negative-grounding canary; Docker/RabbitMQ/Redis; `tests/test_full.py`, `tests/test_rag_pipeline.py`, `tests/test_models_report.py`; multipart upload of real PDF/xlsx files (only rejection paths and .txt tested).

Full run: `pytest tests/test_internal_ingestion.py tests/test_s2s_exam_contract.py tests/test_assessment_generation_refactor.py tests/test_teacher_model_fixes.py educore -q` → **83 passed, 1 skipped** (27 new ingestion + 4 exam-contract + 52 pre-existing; exam endpoint not broken).
