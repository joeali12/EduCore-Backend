"""Trusted actor identity for Python /api routes.

Client-supplied user_id/project_id is never enough. The Backend must send
X-Internal-API-Key plus X-EduCore-Actor-Id after it has authenticated the user.
"""

from __future__ import annotations

import uuid
from dataclasses import dataclass

from fastapi import Header

from educore.api.internal_auth import InternalApiError, verify_internal_key


@dataclass(frozen=True)
class Actor:
    id: uuid.UUID
    role: str


def _parse_uuid(value: str | None, field: str) -> uuid.UUID:
    if not value or not value.strip():
        raise InternalApiError(401, "ACTOR_REQUIRED", f"{field} is required.")
    try:
        return uuid.UUID(value.strip())
    except ValueError as exc:
        raise InternalApiError(400, "INVALID_ACTOR", f"Invalid {field}.") from exc


async def require_actor(
    x_internal_api_key: str | None = Header(default=None),
    x_educore_actor_id: str | None = Header(default=None, alias="X-EduCore-Actor-Id"),
    x_educore_actor_role: str | None = Header(default=None, alias="X-EduCore-Actor-Role"),
) -> Actor:
    verify_internal_key(x_internal_api_key)
    role = (x_educore_actor_role or "student").strip().lower()
    if role not in {"student", "teacher", "service"}:
        role = "student"
    return Actor(id=_parse_uuid(x_educore_actor_id, "X-EduCore-Actor-Id"), role=role)


def assert_same_user(requested: uuid.UUID, actor: Actor) -> None:
    if requested != actor.id and actor.role != "service":
        raise InternalApiError(403, "FORBIDDEN", "Cannot access another user's records.")


def assert_teacher(actor: Actor) -> None:
    if actor.role not in {"teacher", "service"}:
        raise InternalApiError(403, "FORBIDDEN", "Teacher role required.")
