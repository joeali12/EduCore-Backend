"""Shared authentication for service-to-service (Backend -> AI) endpoints."""

from __future__ import annotations

import hmac

from fastapi import Header

from educore.config import settings


class InternalApiError(Exception):
    """Error rendered as ``{"error_code", "message"}`` (the Backend's error shape)."""

    def __init__(self, status: int, code: str, message: str, details: list | None = None):
        super().__init__(message)
        self.status = status
        self.code = code
        self.message = message
        self.details = details


def verify_internal_key(provided: str | None) -> None:
    expected = settings.INTERNAL_API_KEY
    if not expected:
        raise InternalApiError(503, "S2S_DISABLED", "INTERNAL_API_KEY is not configured on the AI service.")
    if not provided or not hmac.compare_digest(provided.encode(), expected.encode()):
        raise InternalApiError(401, "UNAUTHORIZED", "Invalid internal API key.")


async def require_internal_key(x_internal_api_key: str | None = Header(default=None)) -> None:
    """FastAPI dependency: fail closed, constant-time compare."""
    verify_internal_key(x_internal_api_key)
