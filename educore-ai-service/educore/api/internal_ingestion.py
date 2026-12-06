"""Internal (Backend -> AI) ingestion API. All routes require X-Internal-API-Key."""

from __future__ import annotations

import logging
import uuid

from fastapi import APIRouter, Depends, File, Form, Header, UploadFile
from fastapi.responses import JSONResponse
from sqlalchemy.ext.asyncio import AsyncSession

from educore.api.deps import get_session
from educore.api.internal_auth import InternalApiError, require_internal_key
from educore.services.ingestion_service import MAX_FILE_SIZE
from educore.services.internal_ingestion_service import (
    InternalIngestionService,
    parse_metadata,
    validate_idempotency_key,
)
from educore.tasks.ingestion_tasks import process_document_task

logger = logging.getLogger(__name__)
router = APIRouter(
    prefix="/api/internal/ingestions",
    tags=["internal-ingestion"],
    dependencies=[Depends(require_internal_key)],
)


@router.post("")
async def create_ingestion(
    metadata: str | None = Form(default=None),
    file: UploadFile | None = File(default=None),
    idempotency_key: str | None = Header(default=None),
    session: AsyncSession = Depends(get_session),
):
    key = validate_idempotency_key(idempotency_key)
    meta = parse_metadata(metadata)
    if file is None:
        raise InternalApiError(422, "FILE_REQUIRED", "Multipart part 'file' is required.")
    content = await file.read(MAX_FILE_SIZE + 1)

    service = InternalIngestionService(session)
    try:
        outcome = await service.ingest(meta, content, key)
        await session.commit()
    except InternalApiError:
        await session.rollback()
        raise
    except Exception:
        await session.rollback()
        logger.exception("Internal ingestion failed")
        raise InternalApiError(500, "INGESTION_ERROR", "Ingestion could not be accepted.")

    if outcome.dispatch_document_id is not None:
        try:
            task = process_document_task.delay(str(outcome.dispatch_document_id))
            outcome.body["taskId"] = task.id
        except Exception:
            # Document stays 'pending'; the same request (same Idempotency-Key) re-dispatches it.
            logger.exception("Could not enqueue ingestion task")
            raise InternalApiError(
                503, "QUEUE_UNAVAILABLE",
                "File stored but the processing queue is unavailable; retry the same request.",
            )
    return JSONResponse(status_code=outcome.http_status, content=outcome.body)


@router.get("/{tenant_id}/{file_id}")
async def get_ingestion_status(
    tenant_id: uuid.UUID, file_id: uuid.UUID, session: AsyncSession = Depends(get_session)
):
    body = await InternalIngestionService(session).status(tenant_id, file_id)
    if body is None:
        raise InternalApiError(404, "NOT_FOUND", "No ingestion exists for this tenant/file.")
    return body


@router.delete("/{tenant_id}/{file_id}")
async def delete_ingestion(
    tenant_id: uuid.UUID, file_id: uuid.UUID, session: AsyncSession = Depends(get_session)
):
    service = InternalIngestionService(session)
    try:
        body, path = await service.delete(tenant_id, file_id)
        await session.commit()
    except InternalApiError:
        await session.rollback()
        raise
    if path is not None:
        try:
            path.unlink(missing_ok=True)
        except OSError:
            logger.exception("Record deleted but file could not be removed: %s", path)
    return body
