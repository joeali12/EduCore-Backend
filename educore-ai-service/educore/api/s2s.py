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

from fastapi import APIRouter, Header
from fastapi.concurrency import run_in_threadpool
from fastapi.responses import JSONResponse
from pydantic import BaseModel, ConfigDict, Field

from educore.api.internal_auth import InternalApiError, verify_internal_key
from educore.config import settings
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
