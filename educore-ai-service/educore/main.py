"""
FastAPI application entry point.

Creates the app, mounts routes, and runs DB migrations on startup.
"""

from __future__ import annotations

import logging

from collections import defaultdict
from time import time

from fastapi import FastAPI, Request
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse

from educore.api.routes import public_router, router
from educore.api.internal_auth import InternalApiError
from educore.api.internal_ingestion import router as internal_ingestion_router
from educore.api.s2s import router as s2s_router
from educore.config import settings

# ── Logging ─────────────────────────────────────────────────────────
from pathlib import Path
log_dir = Path(settings.STORAGE_DIR) / "logs"
log_dir.mkdir(parents=True, exist_ok=True)

file_handler = logging.FileHandler(log_dir / "api.log", encoding="utf-8")
file_handler.setLevel(logging.INFO)
file_handler.setFormatter(logging.Formatter("%(asctime)s │ %(levelname)-7s │ %(name)s │ %(message)s", datefmt="%Y-%m-%d %H:%M:%S"))

logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s │ %(levelname)-7s │ %(name)s │ %(message)s",
    datefmt="%Y-%m-%d %H:%M:%S",
    handlers=[logging.StreamHandler(), file_handler]
)
logger = logging.getLogger("educore")


# ── App creation ────────────────────────────────────────────────────

app = FastAPI(
    title="EduCore",
    description="RAG-powered educational assistant with Student and Teacher sections",
    version="1.0.0",
    docs_url="/docs",
    redoc_url="/redoc",
)

# CORS — allow Streamlit and other frontends
app.add_middleware(
    CORSMiddleware,
    allow_origins=[
        "http://127.0.0.1:8501",
        "http://localhost:8501",
        "http://127.0.0.1:5173",
        "http://localhost:5173",
    ],
    allow_credentials=False,
    allow_methods=["GET", "POST", "PUT", "DELETE"],
    allow_headers=["Authorization", "Content-Type", "X-Internal-API-Key", "X-EduCore-Actor-Id", "X-EduCore-Actor-Role"],
)

# Mount routes: health is public; the rest of /api requires the internal key.
app.include_router(public_router)
app.include_router(router)
app.include_router(s2s_router)
app.include_router(internal_ingestion_router)

_rate_hits: dict[str, list[float]] = defaultdict(list)


@app.middleware("http")
async def loopback_rate_limit(request: Request, call_next):
    path = request.url.path
    if path in {"/", "/api/health", "/docs", "/redoc", "/openapi.json"}:
        return await call_next(request)
    host = request.client.host if request.client else "unknown"
    now = time()
    if len(_rate_hits) > 1024:
        stale = [k for k, v in _rate_hits.items() if not v or now - v[-1] >= 60]
        for k in stale:
            del _rate_hits[k]
    window = [stamp for stamp in _rate_hits[host] if now - stamp < 60]
    if len(window) >= 180:
        return JSONResponse(
            status_code=429,
            content={"error_code": "RATE_LIMITED", "message": "Too many requests."},
            headers={"Retry-After": "60"},
        )
    window.append(now)
    _rate_hits[host] = window
    return await call_next(request)


@app.exception_handler(InternalApiError)
async def internal_api_error_handler(request, exc: InternalApiError):
    content = {"error_code": exc.code, "message": exc.message}
    return JSONResponse(status_code=exc.status, content=content)


# ── Lifecycle events ────────────────────────────────────────────────

@app.on_event("startup")
async def on_startup():
    """Run on application startup."""
    logger.info("=" * 60)
    logger.info("  EduCore starting up")
    vision_model = (
        settings.OLLAMA_VISION_MODEL
        if settings.active_provider == "ollama"
        else settings.GOOGLE_VISION_MODEL
    )
    logger.info("  RAG chat model: %s (via %s)", settings.active_chat_model, settings.active_provider)
    logger.info("  Image-analysis model: %s (via %s)", vision_model, settings.active_provider)
    logger.info("  Embeddings: %s (%d dims)", settings.EMBEDDING_MODEL_NAME, settings.EMBEDDING_DIMENSIONS)
    logger.info("  Database: %s", settings.DATABASE_URL.split("@")[-1] if "@" in settings.DATABASE_URL else "configured")
    logger.info("=" * 60)

    # Ensure storage directory exists
    settings.storage_path.mkdir(parents=True, exist_ok=True)

    # Pre-warm Ollama model into VRAM when running as live server (skip during pytest)
    import asyncio
    import os
    if settings.active_provider == "ollama" and not os.getenv("PYTEST_CURRENT_TEST"):
        asyncio.create_task(_warmup_ollama())


async def _warmup_ollama() -> None:
    try:
        import httpx
        url = f"{settings.OLLAMA_BASE_URL.rstrip('/')}/api/generate"
        async with httpx.AsyncClient(timeout=20.0, trust_env=False) as client:
            await client.post(
                url,
                json={
                    "model": settings.OLLAMA_CHAT_MODEL,
                    "prompt": "أهلاً",
                    "stream": False,
                    "keep_alive": settings.OLLAMA_KEEP_ALIVE,
                    "options": {"num_predict": 1, "num_ctx": 2048},
                },
            )
        logger.info("  Volt IQ local engine warmed and pinned (%s)", settings.OLLAMA_KEEP_ALIVE)
    except Exception as exc:
        logger.warning("  Volt IQ warmup skipped: %s", exc)


@app.on_event("shutdown")
async def on_shutdown():
    """Cleanup on application shutdown."""
    from educore.database.connection import async_engine
    await async_engine.dispose()
    logger.info("EduCore shut down")


# ── Root ────────────────────────────────────────────────────────────

@app.get("/")
async def root():
    return {
        "service": "EduCore",
        "version": "1.0.0",
        "docs": "/docs",
        "description": "RAG-powered educational assistant",
    }
