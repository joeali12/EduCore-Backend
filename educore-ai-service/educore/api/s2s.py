"""Server-to-server API consumed by the EduCore .NET Backend.

Contract (mirrors Backend ``HttpAiProvider.GenerateExamAsync``):

    POST /api/ai/exams/generate
    Header: X-Internal-API-Key
    Body:   {subject, topic, questionCount, totalMarks, instructions?, sourceMaterial}
    200:    {json, model, promptTokens, completionTokens, costUsd}
            where ``json`` is a string: {title, instructions, questions:[{text, marks, answerKey}]}
    Error:  {error_code, message}
"""

from __future__ import annotations

import json
import logging
import re

from fastapi import APIRouter, Header
from fastapi.concurrency import run_in_threadpool
from fastapi.responses import JSONResponse
from pydantic import BaseModel, ConfigDict, Field

from educore.api.internal_auth import InternalApiError, verify_internal_key
from educore.config import settings
from educore.database.models import UserRole
from educore.rag.embedder import Embedder
from educore.rag.generator import OpenRouterGenerator
from educore.rag.prompts import build_messages
from educore.rag.retriever import RetrievalResult
from educore.teacher_ai.modules.assessment_generator.generator import (
    AssessmentGenerationError,
    generate_assessment,
)
from educore.teacher_ai.modules.assessment_generator.schemas import (
    AssessmentRequest,
    AssessmentType,
    Difficulty,
    QuestionType,
)

logger = logging.getLogger(__name__)
router = APIRouter(prefix="/api/ai", tags=["s2s"])


class ExamGenerateRequest(BaseModel):
    model_config = ConfigDict(extra="ignore")

    subject: str = Field(min_length=1)
    topic: str = Field(min_length=1)
    questionCount: int = Field(ge=1, le=50)
    totalMarks: float = Field(gt=0, le=1000)
    instructions: str | None = None
    sourceMaterial: str | None = None


def _error(status: int, code: str, message: str) -> JSONResponse:
    return JSONResponse(status_code=status, content={"error_code": code, "message": message})


_UNRELATED_ORGANS = (
    "ورك",
    "الورك",
    "رئة",
    "الرئة",
    "رئوي",
    "هرمون",
    "hip",
    "lung",
    "pelvis bone",
)


def _split_material(source: str) -> list[str]:
    paragraphs = [part.strip() for part in re.split(r"\n\s*\n", source) if len(part.strip()) >= settings.MIN_CHUNK_CHARS]
    if paragraphs:
        return paragraphs
    return [source[i:i + settings.CHUNK_SIZE] for i in range(0, len(source), settings.CHUNK_SIZE - settings.CHUNK_OVERLAP)] or [source]


def _dot(left: list[float], right: list[float]) -> float:
    return sum(a * b for a, b in zip(left, right))


def _retrieve_material(source: str, question: str) -> list[RetrievalResult]:
    chunks = _split_material(source)
    try:
        query_vec = Embedder.embed_query(question)
        chunk_vecs = Embedder.embed_texts(chunks)
        ranked = sorted(
            zip(chunks, chunk_vecs),
            key=lambda item: _dot(query_vec, item[1]),
            reverse=True,
        )
        picked = [text for text, _ in ranked[: settings.RETRIEVAL_TOP_K]]
    except Exception:
        logger.exception("Embedding retrieval failed; using lexical overlap")
        tokens = {token.lower() for token in re.findall(r"[A-Za-z\u0600-\u06FF]{3,}", question)}
        scored = []
        for index, paragraph in enumerate(chunks):
            hay = paragraph.lower()
            score = sum(2 for token in tokens if token in hay)
            if index == 0:
                score += 2
            scored.append((score, paragraph))
        scored.sort(key=lambda item: item[0], reverse=True)
        picked = [text for _, text in scored[: settings.RETRIEVAL_TOP_K]]
    if chunks[0] not in picked:
        picked = [chunks[0], *picked[:-1]] if picked else [chunks[0]]
    return [
        RetrievalResult(
            document_id="source-material",
            document_name="course-material",
            page_number=index + 1,
            content=text,
            similarity=1.0,
        )
        for index, text in enumerate(picked)
    ]


def _answer_drifts(answer: str, source: str) -> bool:
    hay = source.lower()
    low = answer.lower()
    for term in _UNRELATED_ORGANS:
        if term in low and term not in hay:
            return True
    if re.search(r"\{|\}\s*\{", answer):
        return True
    head = re.sub(r"\s+", " ", answer.strip())[:70]
    return len(head) >= 40 and head in answer[80:]


def _extractive_fallback(source: str) -> str:
    sentences = [part.strip() for part in re.split(r"(?<=[.؟!])\s+", source) if len(part.strip()) > 40]
    bullets = sentences[:5] or [source[:500]]
    return "من المحتوى:\n" + "\n".join(f"- {item}" for item in bullets)


def _normalize_ar(text: str) -> str:
    return (
        text.replace("أ", "ا")
        .replace("إ", "ا")
        .replace("آ", "ا")
        .replace("ى", "ي")
        .replace("ة", "ه")
        .casefold()
    )


def _is_quiz_request(text: str) -> bool:
    blob = f"{text}\n{_normalize_ar(text)}".casefold()
    return any(
        hint in blob
        for hint in (
            "هاتلي سؤال",
            "هاتلى سؤال",
            "هاتلي سوال",
            "هات سؤال",
            "هات سوال",
            "اسالني",
            "اسألني",
            "اختبرني",
            "سؤال سهل",
            "سوال سهل",
            "سؤال صغير",
            "سوال صغير",
            "سؤال من",
            "سؤال مراجعه",
            "ask me",
            "quiz me",
            "give me a question",
            "طلع لي سؤال",
            "طلعلى سؤال",
            "امتحنني",
            "سؤال كده",
            "سوال كده",
        )
    )


def _quiz_fallback(source: str) -> str:
    words = re.findall(r"[A-Za-z\u0600-\u06FF]{4,}", source)
    term = words[0] if words else "الموضوع"
    return (
        f"سؤال سهل:\nايه المقصود بـ {term} حسب المحتوى؟\n"
        "جاوب بجملة واحدة."
    )


def _history_messages(raw: list[dict] | None) -> list[dict[str, str]]:
    messages: list[dict[str, str]] = []
    for item in (raw or [])[-8:]:
        if not isinstance(item, dict):
            continue
        role = str(item.get("role") or "").strip().lower()
        content = str(item.get("content") or "").strip()
        if role in {"user", "assistant"} and content:
            messages.append({"role": role, "content": content[:800]})
    return messages


def _plain_chat_answer(raw: str | None) -> str:
    text = (raw or "").strip()
    text = re.sub(r"<think>.*?</think>", " ", text, flags=re.DOTALL | re.IGNORECASE)
    text = text.replace("<think>", " ").replace("</think>", " ")
    if text.startswith("```"):
        text = text.strip("`")
        if text.lower().startswith("json"):
            text = text[4:]
        text = text.strip()
    if text.startswith("{") or text.startswith("["):
        try:
            parsed = json.loads(text)
            if isinstance(parsed, dict):
                parts = [str(value).strip() for value in parsed.values() if isinstance(value, str) and value.strip()]
                if parts:
                    return "\n".join(parts)
            if isinstance(parsed, list):
                parts = [str(value).strip() for value in parsed if isinstance(value, str) and value.strip()]
                if parts:
                    return "\n".join(parts)
        except json.JSONDecodeError:
            quoted = re.findall(r'"([^"\\]{12,})"', text)
            if quoted:
                return "\n".join(quoted)
    return " ".join(text.split()).strip()


@router.post("/exams/generate")
async def generate_exam(
    body: ExamGenerateRequest,
    x_internal_api_key: str | None = Header(default=None),
):
    try:
        verify_internal_key(x_internal_api_key)
    except InternalApiError as exc:
        return _error(exc.status, exc.code, exc.message)

    # Grounding: never draft an exam from the model's general knowledge when the
    # caller expects it to be based on course material.
    source = (body.sourceMaterial or "").strip()
    if not source:
        return _error(
            422,
            "SOURCE_MATERIAL_REQUIRED",
            "sourceMaterial is required so the exam is grounded in course material.",
        )

    request = AssessmentRequest(
        subject=body.subject.strip(),
        grade="General",
        topic=body.topic.strip(),
        assessment_type=AssessmentType.EXAM,
        difficulty=Difficulty.MIXED,
        question_types=[QuestionType.SHORT_ANSWER],
        question_count=body.questionCount,
        total_marks=body.totalMarks,
        duration_minutes=max(10, body.questionCount * 3),
        additional_instructions=(body.instructions or "").strip(),
    )
    try:
        result = await run_in_threadpool(generate_assessment, request, 4096, source)
    except AssessmentGenerationError as exc:
        logger.warning("Exam generation rejected by validator: %s", exc)
        return _error(502, "AI_GENERATION_FAILED", str(exc))
    except Exception:
        logger.exception("Exam generation failed")
        return _error(502, "AI_GENERATION_FAILED", "The AI service could not generate the exam.")

    teacher = result.teacher_version
    questions = []
    for q in teacher.questions:
        answer = q.model_answer or q.expected_answer
        if answer is None and q.correct_answer is not None:
            answer = str(q.correct_answer)
        questions.append({"text": q.question_text, "marks": q.marks, "answerKey": answer})

    payload = {
        "title": teacher.title,
        "instructions": "\n".join(teacher.instructions) or None,
        "questions": questions,
    }
    return {
        "json": json.dumps(payload, ensure_ascii=False),
        "model": settings.active_chat_model,
        # The local generator does not report usage; zero is reported honestly.
        "promptTokens": 0,
        "completionTokens": 0,
        "costUsd": 0,
    }


class ChatAskRequest(BaseModel):
    model_config = ConfigDict(extra="ignore")

    question: str = Field(min_length=1, max_length=4000)
    sourceMaterial: str | None = None
    subject: str | None = None
    audience: str | None = None
    history: list[dict] | None = None


@router.post("/chat")
async def grounded_chat(
    body: ChatAskRequest,
    x_internal_api_key: str | None = Header(default=None),
):
    try:
        verify_internal_key(x_internal_api_key)
    except InternalApiError as exc:
        return _error(exc.status, exc.code, exc.message)

    question = body.question.strip()
    source = (body.sourceMaterial or "").strip()[:20000] or "لا يوجد محتوى إضافي."
    subject = (body.subject or "عام").strip()
    role = UserRole.STUDENT if str(body.audience or "").strip().lower() == "student" else UserRole.TEACHER
    quiz = _is_quiz_request(question)

    results = await run_in_threadpool(_retrieve_material, source, question)
    messages = build_messages(
        role,
        question,
        results,
        chat_history=_history_messages(body.history),
    )
    messages[0]["content"] += (
        f"\nبتكلم {'طالب' if role == UserRole.STUDENT else 'مدرس'}. المادة: {subject}. "
        "اتكلم مصري قح. متكتبش فصحى. متطلعش JSON. متذكرش ملفات. افهم الرسالة كسياق مش كلمات متقطعة."
    )
    try:
        generator = OpenRouterGenerator(model_id=settings.active_chat_model)
        answer = await generator.generate(
            messages,
            max_tokens=220 if quiz else 420,
            temperature=0.55,
        )
    except Exception:
        logger.exception("Grounded chat failed")
        return _error(502, "AI_CHAT_FAILED", "المساعد الذكي مش قادر يرد دلوقتي. تأكد إن Ollama شغال.")

    text = _plain_chat_answer(answer)
    if not text:
        text = "مش ماسك الجملة كويس. قولّي تاني بصيغة تانية؟"
    elif quiz and "؟" not in text:
        text = _quiz_fallback("\n".join(item.content for item in results))
    return {"answer": text, "model": settings.active_chat_model}
