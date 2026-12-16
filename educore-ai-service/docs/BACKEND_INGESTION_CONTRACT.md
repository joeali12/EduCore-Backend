# Backend → AI File Ingestion Contract (v1)

Status: **AI side implemented and tested in isolation. Backend side NOT implemented.** Backend→AI ingestion is not working end-to-end until the Backend team builds the client and job below and the canary test (section 11) passes.

Base URL: `AiService:BaseUrl` (e.g. `http://127.0.0.1:8000`). All routes are under `/api/internal/ingestions`.

## 1. Authentication
Every request MUST send `X-Internal-API-Key: <AiService:InternalApiKey>` (same value as the AI service `INTERNAL_API_KEY`).
- Key missing/wrong → `401 UNAUTHORIZED`. AI `INTERNAL_API_KEY` unset → `503 S2S_DISABLED` (fail closed).
- Tenant/owner IDs are accepted **only** from this authenticated channel. The AI service's public routes never create Backend-owned data.

## 2. Submit a file — `POST /api/internal/ingestions`
`multipart/form-data` (the file is sent as bytes; no temp-URL mechanism). Max 50 MB.

Headers: `X-Internal-API-Key`, `Idempotency-Key` (required, 8–128 chars; recommend `ingest:{tenantId}:{fileId}`).

Parts:
| Part | Type | Required |
|---|---|---|
| `file` | binary | yes |
| `metadata` | JSON string (below) | yes |

`metadata` (unknown fields are rejected):
| Field | Type | Required | Notes |
|---|---|---|---|
| `tenantId` | GUID | yes | Backend tenant |
| `fileId` | GUID | yes | Backend `FileObject.Id` — natural key with tenantId |
| `ownerId` | GUID | yes | Backend user who owns/uploaded (teacher) |
| `courseId` | GUID | yes | Backend course/subject offering; one AI project per (tenantId, courseId) |
| `subjectId` | GUID | no | stored as metadata |
| `lessonId` | GUID | no | stored as metadata |
| `courseName` | string ≤255 | no | used only when the AI project is first created |
| `filename` | string 1–500 | yes | original name incl. extension |
| `mimeType` | string | yes | must match extension (table below) |
| `sha256` | 64 hex | no | if present must equal SHA-256 of the bytes |

Allowed types: `.pdf`=`application/pdf`; `.txt`=`text/plain`; `.md`=`text/markdown|text/plain`; `.csv`=`text/csv|text/plain`; `.xlsx`=`application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`. PDF must start `%PDF-`, xlsx must be a zip.

```http
POST /api/internal/ingestions HTTP/1.1
Host: 127.0.0.1:8000
X-Internal-API-Key: educore_ai_local_only
Idempotency-Key: ingest:11111111-1111-1111-1111-111111111111:22222222-2222-2222-2222-222222222222
Content-Type: multipart/form-data; boundary=XX

--XX
Content-Disposition: form-data; name="metadata"
Content-Type: application/json

{"tenantId":"11111111-1111-1111-1111-111111111111","fileId":"22222222-2222-2222-2222-222222222222","ownerId":"33333333-3333-3333-3333-333333333333","courseId":"44444444-4444-4444-4444-444444444444","subjectId":null,"lessonId":null,"courseName":"Biology","filename":"canary.txt","mimeType":"text/plain"}
--XX
Content-Disposition: form-data; name="file"; filename="canary.txt"
Content-Type: text/plain

<file bytes>
--XX--
```
```bash
curl -X POST http://127.0.0.1:8000/api/internal/ingestions \
  -H "X-Internal-API-Key: $KEY" -H "Idempotency-Key: ingest:$TENANT:$FILE" \
  -F 'metadata={"tenantId":"'$TENANT'","fileId":"'$FILE'","ownerId":"'$OWNER'","courseId":"'$COURSE'","filename":"canary.txt","mimeType":"text/plain"};type=application/json' \
  -F "file=@canary.txt;type=text/plain"
```

### Responses
`202 Accepted` — new document queued (or re-queued, see §5):
```json
{"documentId":"<AI doc GUID>","projectId":"<AI project GUID>","ownerUserId":"<AI user GUID>",
 "tenantId":"…","fileId":"…","status":"pending","duplicate":false,"requeued":false,"taskId":"<celery id>"}
```
`200 OK` — exact duplicate already `processing`/`indexed`: same shape, `"duplicate":true,"requeued":false` plus `totalChunks`, no new work.

Errors (all JSON `{"error_code","message","details?"}`):
| HTTP | error_code | Meaning / Backend action |
|---|---|---|
| 401 | UNAUTHORIZED | bad/missing key — config error, don't retry |
| 503 | S2S_DISABLED | AI key unset — config error |
| 413 | FILE_TOO_LARGE | >50 MB — permanent |
| 415 | UNSUPPORTED_FILE_TYPE | ext/MIME/content mismatch — permanent |
| 422 | INVALID_METADATA (`details:[{field,message}]`), INVALID_IDEMPOTENCY_KEY, FILE_REQUIRED, EMPTY_FILE, CHECKSUM_MISMATCH | permanent, fix request |
| 409 | FILE_CONTENT_CONFLICT | same fileId, different bytes. Use new fileId or DELETE first |
| 409 | FILE_METADATA_CONFLICT | same fileId under different courseId |
| 409 | IDEMPOTENCY_KEY_REUSED | key already used for another file |
| 503 | QUEUE_UNAVAILABLE | file stored, queue down — **retry same request** |
| 500 | INGESTION_ERROR | retry with backoff |

## 3. Status — `GET /api/internal/ingestions/{tenantId}/{fileId}`
```json
{"documentId":"…","projectId":"…","tenantId":"…","fileId":"…","status":"indexed","totalChunks":7,"error":null}
```
`status` ∈ `pending | processing | indexed | failed`. When `failed`: `"error":{"code":"NO_TEXT_EXTRACTED|NO_USABLE_CHUNKS|INGESTION_FAILED","message":"…"}` (no stack traces/paths; details only in AI logs). Unknown tenant/file → `404 NOT_FOUND`. Poll every 2–5 s (backoff to 30 s) until `indexed` or `failed`; treat >15 min `pending/processing` as stuck and re-POST.

## 4. ID mapping & tenancy
- Natural key: `(tenantId, fileId)`; the AI `documentId` is its own GUID — **persist it** (new column on `FileObject`/a mapping table) together with `projectId` and `ownerUserId`.
- AI projects: one per `(tenantId, courseId)`, created on first upload. Retrieval is already scoped by `project_id`, so tenants and courses cannot read each other's chunks.
- AI user: one per `(tenantId, ownerId)` (internal pseudo-account, role teacher). AI chat/exam endpoints that take `user_id`/`project_id` must be called with these AI GUIDs (see §10 open items).
- Every internal lookup includes `tenantId`; a different tenant gets 404 for the same `fileId`.

## 5. Idempotency & retry
- Same `(tenantId,fileId)` + same bytes + status `indexed|processing` → `200` duplicate, no work.
- Same file + status `failed` or `pending` → the **same document** is reset to `pending` and re-queued → `202 requeued:true`. No second document/chunk set is ever created. (Re-posting a `pending` doc while its task is still queued may cause a harmless second run: the task deletes and recreates chunks.)
- Backend retry policy: retry on network errors, 500, 503 `QUEUE_UNAVAILABLE` with exponential backoff (e.g. 5 s, 30 s, 2 min, 10 min, max 5), **reusing the same Idempotency-Key**. Never retry other 4xx.
- Concurrent identical requests are safe (unique constraints; loser is treated as duplicate).

## 6. Deletion — `DELETE /api/internal/ingestions/{tenantId}/{fileId}`
`200 {"deleted":true,"fileId":"…","documentId":"…"}`; unknown → `200 {"deleted":false,"fileId":"…"}` (idempotent). Removes the document, all chunks/embeddings and the stored file. `409 DOCUMENT_PROCESSING` while processing — retry later. Backend must call this when a file is deleted/retention-expired (also from `file.retention.delete`), and to replace content (DELETE, then POST with a new `fileId`).

## 7. Backend implementation instructions (.NET)
1. Add `AiIngestionClient` (HttpClient `"ai-service"`, existing `X-Internal-API-Key`) with `SubmitAsync`, `GetStatusAsync`, `DeleteAsync` per above. Stream the file from object storage as `MultipartFormDataContent` (`StringContent(json, "application/json")` named `metadata`, `StreamContent` named `file`). Do not log file contents.
2. Extend `IAiProvider` (or add `IAiIngestionProvider`) + `DisabledAiProvider`/`HttpAiProvider`; keep `GenerateExamAsync` unchanged.
3. Add EF columns/table: `AiDocumentId`, `AiProjectId`, `AiOwnerUserId`, `AiIngestionStatus`, `AiIngestionError`, `AiIngestedAt` keyed by `FileObjectId` (tenant-scoped).
4. On upload completion (after the object is stored, only for course materials with allowed types) enqueue job `ai.file.ingest {fileObjectId}` via `IBackgroundJobQueue` (idempotency key `ai.file.ingest:{id}`) and handle it in `BackgroundJobProcessor.ExecuteAsync` next to `ai.exam.generate`. The job reads the object, computes SHA-256, POSTs, stores the returned IDs, then enqueues a delayed `ai.file.ingest.poll` that calls the status endpoint until `indexed`/`failed`.
5. Map errors: permanent (4xx except 409-conflict handling) → mark failed, no retry; transient → throw so the job queue retries.
6. In `file.retention.delete` (and user delete) call `DeleteAsync` before/after deleting the object.
7. Expose ingestion status to the frontend from existing file DTOs.
8. Tests: unit-test the client with a mock handler (headers, multipart parts, error mapping); integration-test against the AI service with the canary file.
9. Config: `AiService__Enabled=true`, `AiService__BaseUrl`, `AiService__InternalApiKey` (= AI `INTERNAL_API_KEY`).

## 8. AI-side setup
`INTERNAL_API_KEY` in AI `.env`; run `alembic upgrade head` (adds migration `004_external_ingestion`); API + Celery worker must both run (`-Q educore.process`).

## 9. What exists vs. what is missing
Exists (AI): endpoints above, migration 004, tests with mocked DB/queue/embeddings. Missing: Backend client/job (everything in §7), end-to-end canary run on Postgres+pgvector with real embeddings.

## 10. Open items for the joint team
- AI public chat/student/teacher endpoints still take plain `project_id`/`user_id` query params with no authentication (pre-existing, unchanged). The frontend/Backend must pass the `projectId`/`ownerUserId` returned here; students have no AI user yet — decide whether Backend creates AI users for students or proxies chat.
- Project owner is the first uploader for that course.

## 11. End-to-end canary acceptance test
Upload a `.txt` containing "Virellium-27 … recovery rate 83.6% … room K-14 … 19 days" through the Backend; verify the job calls this API, status reaches `indexed` with `totalChunks>0`, retrieval over `projectId` returns the chunk, student AI answers "83.6%", and a question about blood glucose is refused/unknown. Then delete the file and verify chunks are gone.
