"""Tests for the internal Backend->AI ingestion API.

MOCKED / SUBSTITUTED (see CHANGES.md):
  * Database: file-based SQLite (aiosqlite + sqlite3), NOT PostgreSQL/pgvector.
  * Celery broker: ``process_document_task.delay`` is a MagicMock (no RabbitMQ).
  * Embeddings: ``Embedder.embed_texts`` returns fixed 384-dim vectors (no model).
REAL: routing, auth, validation, ingestion service, storage on disk, and the
real ``process_document_task`` body (extractor + chunker) for .txt files.
"""
import asyncio
import hashlib
import json
import uuid
from pathlib import Path
from unittest.mock import MagicMock, patch

import pytest
from fastapi.testclient import TestClient
from sqlalchemy import create_engine, func, select
from sqlalchemy.ext.asyncio import async_sessionmaker, create_async_engine
from sqlalchemy.orm import sessionmaker

from educore.api import deps, internal_ingestion
from educore.config import settings
from educore.database.models import Base, Chunk, Document, DocumentStatus, Project
from educore.main import app
from educore.tasks import ingestion_tasks

KEY = {"X-Internal-API-Key": "test-key"}
TEXT = ("Virellium-27 recovery rate is 83.6%. The experiment ran in room K-14 "
        "for exactly 19 days under Dr. Salma Nover. " * 6).encode()


@pytest.fixture()
def env(tmp_path, monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "test-key")
    monkeypatch.setattr(settings, "STORAGE_DIR", str(tmp_path / "storage"))
    db = tmp_path / "t.db"
    aengine = create_async_engine(f"sqlite+aiosqlite:///{db}")
    sengine = create_engine(f"sqlite:///{db}")
    Base.metadata.create_all(sengine)
    ASession = async_sessionmaker(aengine, expire_on_commit=False)
    SSession = sessionmaker(sengine, expire_on_commit=False)

    async def _get_session():
        async with ASession() as s:
            yield s

    app.dependency_overrides[deps.get_session] = _get_session
    app.dependency_overrides[internal_ingestion.get_session] = _get_session
    delay = MagicMock(return_value=MagicMock(id="task-1"))
    monkeypatch.setattr(internal_ingestion.process_document_task, "delay", delay)
    monkeypatch.setattr(ingestion_tasks, "get_sync_session", lambda: SSession())
    monkeypatch.setattr(
        ingestion_tasks.Embedder, "embed_texts",
        staticmethod(lambda texts: [[0.1] * settings.EMBEDDING_DIMENSIONS for _ in texts]),
    )
    yield type("Env", (), {"client": TestClient(app), "delay": delay, "S": SSession})
    app.dependency_overrides.clear()
    aengine.dispose  # engines are per-test temp files


def meta(**over):
    m = {"tenantId": str(uuid.UUID(int=1)), "fileId": str(uuid.UUID(int=10)),
         "ownerId": str(uuid.UUID(int=100)), "courseId": str(uuid.UUID(int=1000)),
         "subjectId": str(uuid.UUID(int=7)), "lessonId": None, "courseName": "Biology",
         "filename": "canary.txt", "mimeType": "text/plain"}
    m.update(over)
    return m


def post(env, m=None, content=TEXT, key="idem-key-0001", headers=None, drop_file=False):
    h = {**KEY, "Idempotency-Key": key} if headers is None else headers
    files = None if drop_file else {"file": ("canary.txt", content, "text/plain")}
    return env.client.post("/api/internal/ingestions", data={"metadata": json.dumps(m or meta())},
                           files=files, headers=h)


def run_task(doc_id):
    return ingestion_tasks.process_document_task(doc_id)


# 1 ── success
def test_successful_ingestion(env):
    r = post(env)
    assert r.status_code == 202, r.text
    b = r.json()
    assert b["status"] == "pending" and b["duplicate"] is False
    assert b["fileId"] == str(uuid.UUID(int=10)) and b["tenantId"] == str(uuid.UUID(int=1))
    env.delay.assert_called_once_with(b["documentId"])
    stored = list((Path(settings.STORAGE_DIR) / "documents").glob(f"{b['documentId']}_*"))
    assert len(stored) == 1 and stored[0].read_bytes() == TEXT


# 2 ── auth
@pytest.mark.parametrize("hdr", [{"Idempotency-Key": "idem-key-0001"},
                                 {"X-Internal-API-Key": "wrong", "Idempotency-Key": "idem-key-0001"}])
def test_missing_or_wrong_key(env, hdr):
    r = post(env, headers=hdr)
    assert r.status_code == 401 and r.json()["error_code"] == "UNAUTHORIZED"
    assert env.client.get(f"/api/internal/ingestions/{uuid.uuid4()}/{uuid.uuid4()}").status_code == 401
    assert env.client.delete(f"/api/internal/ingestions/{uuid.uuid4()}/{uuid.uuid4()}").status_code == 401
    env.delay.assert_not_called()


def test_fails_closed_when_key_not_configured(env, monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "")
    assert post(env).status_code == 503


# 3 ── metadata
@pytest.mark.parametrize("bad", [{"tenantId": None}, {"courseId": "nope"}, {"ownerId": None},
                                 {"filename": ""}, {"unexpected": 1}, {"sha256": "abc"}])
def test_invalid_metadata(env, bad):
    m = meta(); m.update(bad)
    if bad.get("tenantId", 1) is None: m.pop("tenantId")
    if bad.get("ownerId", 1) is None: m.pop("ownerId")
    r = post(env, m)
    assert r.status_code == 422 and r.json()["error_code"] == "INVALID_METADATA"


def test_missing_idempotency_key_and_file(env):
    assert post(env, headers=KEY).json()["error_code"] == "INVALID_IDEMPOTENCY_KEY"
    assert post(env, drop_file=True).json()["error_code"] == "FILE_REQUIRED"


def test_checksum_mismatch(env):
    r = post(env, meta(sha256="0" * 64))
    assert r.status_code == 422 and r.json()["error_code"] == "CHECKSUM_MISMATCH"
    ok = post(env, meta(sha256=hashlib.sha256(TEXT).hexdigest()))
    assert ok.status_code == 202


# 4 ── unsupported type
@pytest.mark.parametrize("filename,mime", [("x.exe", "application/octet-stream"),
                                           ("x.docx", "application/msword"),
                                           ("x.txt", "application/pdf")])
def test_unsupported_type(env, filename, mime):
    r = post(env, meta(filename=filename, mimeType=mime))
    assert r.status_code == 415 and r.json()["error_code"] == "UNSUPPORTED_FILE_TYPE"


def test_fake_pdf_and_empty_file_rejected(env):
    r = post(env, meta(filename="a.pdf", mimeType="application/pdf"), content=b"not a pdf")
    assert r.status_code == 415
    assert post(env, content=b"").json()["error_code"] == "EMPTY_FILE"


# 5 ── duplicate
def test_duplicate_request_is_idempotent(env):
    first = post(env).json()
    run_task(first["documentId"])
    env.delay.reset_mock()
    second = post(env)
    assert second.status_code == 200
    b = second.json()
    assert b["duplicate"] is True and b["documentId"] == first["documentId"] and b["status"] == "indexed"
    env.delay.assert_not_called()
    with env.S() as s:
        assert s.scalar(select(func.count()).select_from(Document)) == 1


def test_same_file_different_content_conflicts(env):
    post(env)
    r = post(env, content=TEXT + b" changed")
    assert r.status_code == 409 and r.json()["error_code"] == "FILE_CONTENT_CONFLICT"


def test_idempotency_key_reuse_for_other_file_conflicts(env):
    post(env)
    r = post(env, meta(fileId=str(uuid.UUID(int=11))))
    assert r.status_code == 409 and r.json()["error_code"] == "IDEMPOTENCY_KEY_REUSED"


# 6 ── tenant isolation
def test_tenant_isolation(env):
    a = post(env).json()
    t2 = str(uuid.UUID(int=2))
    # Same fileId/course under another tenant is a different document and project.
    b = post(env, meta(tenantId=t2), key="idem-key-0002").json()
    assert a["documentId"] != b["documentId"] and a["projectId"] != b["projectId"]
    run_task(a["documentId"]); run_task(b["documentId"])
    with env.S() as s:
        pa = {c.project_id for c in s.scalars(select(Chunk).where(Chunk.document_id == uuid.UUID(a["documentId"])))}
        assert pa == {uuid.UUID(a["projectId"])}
        assert s.get(Project, uuid.UUID(a["projectId"])).external_tenant_id == str(uuid.UUID(int=1))
    # Tenant 3 cannot see / delete tenant 1's file by guessing its fileId.
    t3 = uuid.UUID(int=3)
    fid = uuid.UUID(int=10)
    assert env.client.get(f"/api/internal/ingestions/{t3}/{fid}", headers=KEY).status_code == 404
    assert env.client.delete(f"/api/internal/ingestions/{t3}/{fid}", headers=KEY).json()["deleted"] is False
    assert env.client.get(f"/api/internal/ingestions/{uuid.UUID(int=1)}/{fid}", headers=KEY).status_code == 200


# 7 ── status transitions
def test_status_transitions(env):
    d = post(env).json()
    url = f"/api/internal/ingestions/{uuid.UUID(int=1)}/{uuid.UUID(int=10)}"
    assert env.client.get(url, headers=KEY).json()["status"] == "pending"
    seen = {}
    orig = ingestion_tasks.DocumentExtractor.extract

    def spy(*a, **k):  # observe the status mid-task
        seen["during"] = env.client.get(url, headers=KEY).json()["status"]
        return orig(*a, **k)

    with patch.object(ingestion_tasks.DocumentExtractor, "extract", spy):
        run_task(d["documentId"])
    assert seen["during"] == "processing"
    done = env.client.get(url, headers=KEY).json()
    assert done["status"] == "indexed" and done["totalChunks"] > 0 and done["error"] is None


# 8 ── failed ingestion
def test_failed_ingestion_reports_safe_error(env):
    d = post(env).json()
    with patch.object(ingestion_tasks.DocumentExtractor, "extract", return_value=[]):
        run_task(d["documentId"])
    s = env.client.get(f"/api/internal/ingestions/{uuid.UUID(int=1)}/{uuid.UUID(int=10)}", headers=KEY).json()
    assert s["status"] == "failed" and s["error"]["code"] == "NO_TEXT_EXTRACTED"


def test_unexpected_failure_hides_internals(env):
    d = post(env).json()
    boom = RuntimeError("secret /srv/path password=hunter2")
    with patch.object(ingestion_tasks.DocumentExtractor, "extract", side_effect=boom), \
         patch.object(type(ingestion_tasks.process_document_task), "retry", side_effect=boom, create=True):
        try:
            run_task(d["documentId"])
        except Exception:
            pass
    s = env.client.get(f"/api/internal/ingestions/{uuid.UUID(int=1)}/{uuid.UUID(int=10)}", headers=KEY)
    assert s.json()["status"] == "failed"
    assert "hunter2" not in s.text and "/srv/path" not in s.text
    assert s.json()["error"]["code"] == "INGESTION_FAILED"


# 9 ── retry
def test_retry_after_failure_requeues_same_document(env):
    d = post(env).json()
    with patch.object(ingestion_tasks.DocumentExtractor, "extract", return_value=[]):
        run_task(d["documentId"])
    env.delay.reset_mock()
    r = post(env)  # same Idempotency-Key, same bytes
    assert r.status_code == 202 and r.json()["requeued"] is True
    assert r.json()["documentId"] == d["documentId"] and r.json()["status"] == "pending"
    env.delay.assert_called_once_with(d["documentId"])
    run_task(d["documentId"])
    with env.S() as s:
        doc = s.get(Document, uuid.UUID(d["documentId"]))
        assert doc.status == DocumentStatus.INDEXED
        assert s.scalar(select(func.count()).select_from(Document)) == 1


def test_queue_outage_returns_503_then_retry_succeeds(env):
    env.delay.side_effect = ConnectionError("broker down")
    r = post(env)
    assert r.status_code == 503 and r.json()["error_code"] == "QUEUE_UNAVAILABLE"
    env.delay.side_effect = None
    env.delay.return_value = MagicMock(id="t2")
    r2 = post(env)
    assert r2.status_code == 202 and r2.json()["requeued"] is True


# 10 ── deletion
def test_delete_removes_document_chunks_and_file(env):
    d = post(env).json()
    run_task(d["documentId"])
    url = f"/api/internal/ingestions/{uuid.UUID(int=1)}/{uuid.UUID(int=10)}"
    r = env.client.delete(url, headers=KEY)
    assert r.status_code == 200 and r.json()["deleted"] is True
    with env.S() as s:
        assert s.scalar(select(func.count()).select_from(Document)) == 0
        assert s.scalar(select(func.count()).select_from(Chunk)) == 0
    assert not list((Path(settings.STORAGE_DIR) / "documents").glob("*"))
    assert env.client.get(url, headers=KEY).status_code == 404
    assert env.client.delete(url, headers=KEY).json()["deleted"] is False  # idempotent


def test_delete_blocked_while_processing(env):
    d = post(env).json()
    with env.S() as s:
        s.get(Document, uuid.UUID(d["documentId"])).status = DocumentStatus.PROCESSING
        s.commit()
    r = env.client.delete(f"/api/internal/ingestions/{uuid.UUID(int=1)}/{uuid.UUID(int=10)}", headers=KEY)
    assert r.status_code == 409 and r.json()["error_code"] == "DOCUMENT_PROCESSING"
