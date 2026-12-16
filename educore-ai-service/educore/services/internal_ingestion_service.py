"""Ingestion of Backend-owned files (internal API).

Reuses the existing pipeline: the file is stored under ``storage/documents``,
a ``Document`` row is created in the existing table, and the existing Celery
task ``process_document_task`` performs extract -> chunk -> embed -> store.
Nothing here re-implements parsing, chunking or embedding.

Tenant isolation: every Backend (tenantId, courseId) maps to its own
``Project``; retrieval is already scoped by ``project_id``. Every lookup in
this module is keyed by ``external_tenant_id``.
"""

from __future__ import annotations

import hashlib
import logging
import uuid
from dataclasses import dataclass
from pathlib import Path

from pydantic import BaseModel, ConfigDict, Field, ValidationError, field_validator
from sqlalchemy import select
from sqlalchemy.exc import IntegrityError
from sqlalchemy.ext.asyncio import AsyncSession

from educore.api.internal_auth import InternalApiError
from educore.config import settings
from educore.database.models import Document, DocumentStatus, Project, User, UserRole
from educore.services.ingestion_service import ALLOWED_EXTENSIONS, MAX_FILE_SIZE

logger = logging.getLogger(__name__)

ALLOWED_MIME = {
    "pdf": {"application/pdf"},
    "txt": {"text/plain"},
    "md": {"text/markdown", "text/plain", "text/x-markdown"},
    "csv": {"text/csv", "text/plain", "application/csv"},
    "xlsx": {"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"},
}
# Failure messages that are safe to show the Backend. Anything else is hidden.
SAFE_ERRORS = {
    "No text could be extracted from the document.": "NO_TEXT_EXTRACTED",
    "Document produced no usable chunks.": "NO_USABLE_CHUNKS",
}


class IngestionMetadata(BaseModel):
    model_config = ConfigDict(extra="forbid")

    tenantId: uuid.UUID
    fileId: uuid.UUID
    ownerId: uuid.UUID
    courseId: uuid.UUID
    subjectId: uuid.UUID | None = None
    lessonId: uuid.UUID | None = None
    courseName: str | None = Field(default=None, max_length=255)
    filename: str = Field(min_length=1, max_length=500)
    mimeType: str = Field(min_length=3, max_length=150)
    sha256: str | None = Field(default=None, pattern=r"^[0-9a-fA-F]{64}$")

    @field_validator("filename")
    @classmethod
    def _filename(cls, v: str) -> str:
        name = Path(v.replace("\\", "/")).name.strip()
        if not name or name in {".", ".."}:
            raise ValueError("filename is invalid")
        return name


@dataclass
class IngestionOutcome:
    http_status: int
    body: dict
    dispatch_document_id: uuid.UUID | None = None


def parse_metadata(raw: str | None) -> IngestionMetadata:
    if not raw:
        raise InternalApiError(422, "INVALID_METADATA", "Form field 'metadata' (JSON) is required.")
    try:
        return IngestionMetadata.model_validate_json(raw)
    except ValidationError as exc:
        details = [{"field": ".".join(str(p) for p in e["loc"]), "message": e["msg"]} for e in exc.errors()]
        raise InternalApiError(422, "INVALID_METADATA", "Metadata validation failed.", details)


def validate_file(meta: IngestionMetadata, content: bytes) -> str:
    """Return the normalised extension; raise InternalApiError on any problem."""
    ext = Path(meta.filename).suffix.lower().strip(".")
    if ext not in ALLOWED_EXTENSIONS:
        raise InternalApiError(
            415, "UNSUPPORTED_FILE_TYPE",
            f"Unsupported file type '.{ext}'. Allowed: {', '.join(sorted(ALLOWED_EXTENSIONS))}.",
        )
    mime = meta.mimeType.split(";")[0].strip().lower()
    if mime not in ALLOWED_MIME[ext]:
        raise InternalApiError(
            415, "UNSUPPORTED_FILE_TYPE", f"MIME type '{mime}' does not match a .{ext} file."
        )
    if not content:
        raise InternalApiError(422, "EMPTY_FILE", "The uploaded file is empty.")
    if len(content) > MAX_FILE_SIZE:
        raise InternalApiError(413, "FILE_TOO_LARGE", f"Maximum file size is {MAX_FILE_SIZE // (1024 * 1024)} MB.")
    if ext == "pdf" and not content.lstrip()[:5] == b"%PDF-":
        raise InternalApiError(415, "UNSUPPORTED_FILE_TYPE", "File content is not a PDF.")
    if ext == "xlsx" and not content.startswith(b"PK"):
        raise InternalApiError(415, "UNSUPPORTED_FILE_TYPE", "File content is not an .xlsx workbook.")
    digest = hashlib.sha256(content).hexdigest()
    if meta.sha256 and meta.sha256.lower() != digest:
        raise InternalApiError(422, "CHECKSUM_MISMATCH", "sha256 does not match the uploaded bytes.")
    return ext


def validate_idempotency_key(key: str | None) -> str:
    if not key or not (8 <= len(key.strip()) <= 128):
        raise InternalApiError(422, "INVALID_IDEMPOTENCY_KEY", "Header 'Idempotency-Key' (8-128 chars) is required.")
    return key.strip()


def _view(doc: Document, project: Project | None = None, **extra) -> dict:
    project_id = doc.project_id
    return {
        "documentId": str(doc.id),
        "projectId": str(project_id),
        "tenantId": doc.external_tenant_id,
        "fileId": doc.external_file_id,
        "status": doc.status.value,
        **extra,
    }


class InternalIngestionService:
    def __init__(self, session: AsyncSession):
        self.session = session

    # ── lookups (always tenant-scoped) ──────────────────────────────
    async def _by_file(self, tenant: str, file_id: str) -> Document | None:
        res = await self.session.execute(
            select(Document).where(
                Document.external_tenant_id == tenant, Document.external_file_id == file_id
            )
        )
        return res.scalar_one_or_none()

    async def _by_key(self, tenant: str, key: str) -> Document | None:
        res = await self.session.execute(
            select(Document).where(
                Document.external_tenant_id == tenant, Document.idempotency_key == key
            )
        )
        return res.scalar_one_or_none()

    async def _owner(self, tenant: str, owner: str) -> User:
        email = f"backend-{tenant}-{owner}@educore.invalid"
        res = await self.session.execute(select(User).where(User.email == email))
        user = res.scalar_one_or_none()
        if user:
            return user
        try:
            async with self.session.begin_nested():
                user = User(name=f"Backend user {owner}", email=email, role=UserRole.TEACHER)
                self.session.add(user)
                await self.session.flush()
            return user
        except IntegrityError:
            res = await self.session.execute(select(User).where(User.email == email))
            return res.scalar_one()

    async def _project(self, meta: IngestionMetadata, owner: User) -> Project:
        tenant, course = str(meta.tenantId), str(meta.courseId)
        stmt = select(Project).where(
            Project.external_tenant_id == tenant, Project.external_course_id == course
        )
        project = (await self.session.execute(stmt)).scalar_one_or_none()
        if project:
            return project
        try:
            async with self.session.begin_nested():
                project = Project(
                    name=meta.courseName or f"Course {course}",
                    description="Created by Backend ingestion",
                    owner_id=owner.id,
                    external_tenant_id=tenant,
                    external_course_id=course,
                )
                self.session.add(project)
                await self.session.flush()
            return project
        except IntegrityError:
            return (await self.session.execute(stmt)).scalar_one()

    # ── ingest ──────────────────────────────────────────────────────
    async def ingest(
        self, meta: IngestionMetadata, content: bytes, idem_key: str
    ) -> IngestionOutcome:
        ext = validate_file(meta, content)
        digest = hashlib.sha256(content).hexdigest()
        tenant, file_id = str(meta.tenantId), str(meta.fileId)

        existing = await self._by_file(tenant, file_id)
        if existing is None:
            keyed = await self._by_key(tenant, idem_key)
            if keyed is not None:
                raise InternalApiError(
                    409, "IDEMPOTENCY_KEY_REUSED", "This Idempotency-Key was already used for a different file."
                )
            try:
                return await self._create(meta, content, ext, digest, idem_key)
            except IntegrityError:
                # Concurrent identical request won the race; treat as duplicate.
                await self.session.rollback()
                existing = await self._by_file(tenant, file_id)
                if existing is None:
                    raise InternalApiError(409, "CONFLICT", "Concurrent ingestion conflict; retry.")
        return await self._duplicate(existing, meta, content, digest)

    async def _create(self, meta, content: bytes, ext: str, digest: str, idem_key: str) -> IngestionOutcome:
        owner = await self._owner(str(meta.tenantId), str(meta.ownerId))
        project = await self._project(meta, owner)
        doc_id = uuid.uuid4()
        path = self._store(doc_id, meta.filename, content)
        try:
            doc = Document(
                id=doc_id,
                project_id=project.id,
                filename=meta.filename,
                file_type=ext,
                file_size=len(content),
                file_path=str(path),
                status=DocumentStatus.PENDING,
                external_tenant_id=str(meta.tenantId),
                external_file_id=str(meta.fileId),
                idempotency_key=idem_key,
                content_sha256=digest,
                mime_type=meta.mimeType.split(";")[0].strip().lower(),
                source_metadata={
                    "ownerId": str(meta.ownerId),
                    "courseId": str(meta.courseId),
                    "subjectId": str(meta.subjectId) if meta.subjectId else None,
                    "lessonId": str(meta.lessonId) if meta.lessonId else None,
                },
            )
            self.session.add(doc)
            await self.session.flush()
        except Exception:
            path.unlink(missing_ok=True)
            raise
        return IngestionOutcome(
            202,
            _view(doc, ownerUserId=str(owner.id), duplicate=False, requeued=False),
            dispatch_document_id=doc.id,
        )

    async def _duplicate(self, doc: Document, meta, content: bytes, digest: str) -> IngestionOutcome:
        if doc.content_sha256 != digest:
            raise InternalApiError(
                409, "FILE_CONTENT_CONFLICT",
                "fileId already exists with different content. Use a new fileId or DELETE first.",
            )
        project = await self.session.get(Project, doc.project_id)
        if project is None or project.external_course_id != str(meta.courseId):
            raise InternalApiError(409, "FILE_METADATA_CONFLICT", "fileId already exists under a different course.")
        if doc.status in (DocumentStatus.FAILED, DocumentStatus.PENDING):
            # Retry: re-dispatch the existing document; never create a second one.
            if not Path(doc.file_path).is_file():
                Path(doc.file_path).parent.mkdir(parents=True, exist_ok=True)
                Path(doc.file_path).write_bytes(content)
            doc.status = DocumentStatus.PENDING
            doc.error_message = None
            doc.total_chunks = 0
            await self.session.flush()
            return IngestionOutcome(
                202, _view(doc, ownerUserId=str(project.owner_id), duplicate=True, requeued=True),
                dispatch_document_id=doc.id,
            )
        return IngestionOutcome(
            200, _view(doc, ownerUserId=str(project.owner_id), duplicate=True, requeued=False,
                       totalChunks=doc.total_chunks or 0),
        )

    @staticmethod
    def _store(doc_id: uuid.UUID, filename: str, content: bytes) -> Path:
        directory = settings.storage_path / "documents"
        directory.mkdir(parents=True, exist_ok=True)
        path = directory / f"{doc_id}_{Path(filename).name}"
        path.write_bytes(content)
        return path

    # ── status / delete ─────────────────────────────────────────────
    async def status(self, tenant: uuid.UUID, file_id: uuid.UUID) -> dict | None:
        doc = await self._by_file(str(tenant), str(file_id))
        if doc is None:
            return None
        body = _view(doc, totalChunks=doc.total_chunks or 0, error=None)
        if doc.status == DocumentStatus.FAILED:
            code = SAFE_ERRORS.get(doc.error_message or "", "INGESTION_FAILED")
            msg = doc.error_message if code != "INGESTION_FAILED" else "Processing failed; see AI service logs."
            body["error"] = {"code": code, "message": msg}
        return body

    async def delete(self, tenant: uuid.UUID, file_id: uuid.UUID) -> tuple[dict, Path | None]:
        doc = await self._by_file(str(tenant), str(file_id))
        if doc is None:
            return {"deleted": False, "fileId": str(file_id)}, None
        if doc.status == DocumentStatus.PROCESSING:
            raise InternalApiError(409, "DOCUMENT_PROCESSING", "Cannot delete while processing; retry later.")
        path = Path(doc.file_path).resolve()
        if (settings.storage_path / "documents").resolve() not in path.parents:
            raise InternalApiError(500, "INVALID_STORAGE_PATH", "Invalid document storage path.")
        body = {"deleted": True, "fileId": str(file_id), "documentId": str(doc.id)}
        await self.session.delete(doc)  # chunks cascade (ORM + FK ON DELETE CASCADE)
        await self.session.flush()
        return body, path
