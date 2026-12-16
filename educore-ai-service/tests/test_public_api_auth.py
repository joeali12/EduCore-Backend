"""Negative tests: /api is fail-closed and does not trust client user_id."""

from __future__ import annotations

import uuid

from fastapi.testclient import TestClient

from educore.api.deps import get_session
from educore.config import settings
from educore.main import app


async def _no_db():
    yield None


app.dependency_overrides[get_session] = _no_db
client = TestClient(app)
ACTOR = str(uuid.uuid4())
OTHER = str(uuid.uuid4())
KEY_HEADERS = {
    "X-Internal-API-Key": "k",
    "X-EduCore-Actor-Id": ACTOR,
    "X-EduCore-Actor-Role": "student",
}


def test_health_is_public():
    response = client.get("/api/health")
    assert response.status_code == 200


def test_users_without_key_is_rejected(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "k")
    response = client.get("/api/users")
    assert response.status_code in {401, 403}


def test_users_wrong_key_is_rejected(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "k")
    response = client.get("/api/users", headers={"X-Internal-API-Key": "nope", "X-EduCore-Actor-Id": ACTOR})
    assert response.status_code == 401


def test_users_empty_key_fails_closed(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "")
    response = client.get("/api/users", headers=KEY_HEADERS)
    assert response.status_code == 503
    assert response.json()["error_code"] == "S2S_DISABLED"


def test_users_enumeration_forbidden_with_valid_key(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "k")
    response = client.get("/api/users", headers=KEY_HEADERS)
    assert response.status_code == 403
    assert response.json()["error_code"] == "FORBIDDEN"


def test_cannot_read_another_user_profile(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "k")
    response = client.get(f"/api/users/{OTHER}", headers=KEY_HEADERS)
    assert response.status_code == 403


def test_cannot_list_another_owners_projects(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "k")
    response = client.get("/api/projects", params={"owner_id": OTHER}, headers=KEY_HEADERS)
    assert response.status_code == 403


def test_cannot_list_chat_as_another_user(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "k")
    response = client.get(
        "/api/chat/sessions",
        params={"user_id": OTHER, "project_id": str(uuid.uuid4())},
        headers=KEY_HEADERS,
    )
    assert response.status_code == 403


def test_student_cannot_call_teacher_materials(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "k")
    response = client.get(
        "/api/teacher/materials",
        params={
            "user_id": ACTOR,
            "project_id": str(uuid.uuid4()),
            "document_id": str(uuid.uuid4()),
            "topic": "cell",
        },
        headers=KEY_HEADERS,
    )
    assert response.status_code == 403


def test_error_body_does_not_include_key_material(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "k")
    response = client.get("/api/users", headers={"X-Internal-API-Key": "secret-value", "X-EduCore-Actor-Id": ACTOR})
    body = response.text.lower()
    assert "secret-value" not in body
    assert "internal_api_key" not in body


def test_require_session_owner_allows_service_and_owner_blocks_mismatch():
    import asyncio
    from types import SimpleNamespace
    import pytest
    from educore.services.chat_service import ChatService

    owner_id = uuid.uuid4()
    other_id = uuid.uuid4()
    session_id = uuid.uuid4()
    fake_chat = SimpleNamespace(id=session_id, user_id=owner_id)

    class _FakeRepo:
        async def get_by_id(self, sid):
            return fake_chat if sid == session_id else None

    svc = ChatService.__new__(ChatService)
    svc.chat_repo = _FakeRepo()

    assert asyncio.run(svc.require_session_owner(session_id, owner_id, "student")) is fake_chat
    assert asyncio.run(svc.require_session_owner(session_id, other_id, "service")) is fake_chat
    with pytest.raises(PermissionError):
        asyncio.run(svc.require_session_owner(session_id, other_id, "student"))
