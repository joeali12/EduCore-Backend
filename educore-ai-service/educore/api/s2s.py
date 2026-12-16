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

import hashlib
import json
import logging
import re
from time import monotonic

from fastapi import APIRouter, Header
from fastapi.concurrency import run_in_threadpool
from fastapi.responses import JSONResponse, StreamingResponse
from pydantic import BaseModel, ConfigDict, Field

from educore.api.internal_auth import InternalApiError, verify_internal_key
from educore.config import settings
from educore.database.models import UserRole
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
    easyCount: int | None = Field(default=None, ge=0, le=50)
    mediumCount: int | None = Field(default=None, ge=0, le=50)
    hardCount: int | None = Field(default=None, ge=0, le=50)
    questionTypes: list[str] | None = None
    allowGeneralKnowledge: bool = False


def _error(status: int, code: str, message: str) -> JSONResponse:
    return JSONResponse(status_code=status, content={"error_code": code, "message": message})


def _split_material(source: str) -> list[str]:
    paragraphs = [part.strip() for part in re.split(r"\n\s*\n", source) if len(part.strip()) >= settings.MIN_CHUNK_CHARS]
    if paragraphs:
        return paragraphs
    return [source[i:i + settings.CHUNK_SIZE] for i in range(0, len(source), settings.CHUNK_SIZE - settings.CHUNK_OVERLAP)] or [source]


_TASHKEEL_RE = re.compile(r"[\u064B-\u065F\u0670]")
_CHAT_CACHE: dict[str, tuple[float, dict[str, str]]] = {}
_CHAT_CACHE_TTL = 60.0
_CHAT_CACHE_MAX = 128


def _normalize_ar(text: str) -> str:
    cleaned = _TASHKEEL_RE.sub("", text or "")
    return (
        cleaned.replace("أ", "ا")
        .replace("إ", "ا")
        .replace("آ", "ا")
        .replace("ى", "ي")
        .replace("ة", "ه")
        .casefold()
    )


def _retrieve_material(source: str, question: str) -> list[RetrievalResult]:
    if not (source or "").strip():
        return []
    chunks = _split_material(source)
    if len(source) <= 7000:
        picked = chunks
    else:
        norm_q = _normalize_ar(question)
        tokens = {token for token in re.findall(r"[A-Za-z0-9\u0600-\u06FF]{2,}", norm_q)}
        top_k = max(settings.RETRIEVAL_TOP_K, 4)
        scored: list[tuple[int, int, str]] = []
        for index, paragraph in enumerate(chunks):
            hay = _normalize_ar(paragraph)
            score = sum(2 for token in tokens if token in hay)
            if norm_q and len(norm_q) >= 4 and norm_q in hay:
                score += 4
            if index == 0:
                score += 2
            scored.append((score, -index, paragraph))
        scored.sort(key=lambda item: (item[0], item[1]), reverse=True)
        picked = [text for _, _, text in scored[:top_k]]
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


_STRAY_TAG_RE = re.compile(r"\[مقطع\s*\d+\]\s*")
_FOREIGN_SCRIPT_RE = re.compile(r"[\u3040-\u30ff\u3400-\u4dbf\u4e00-\u9fff\uac00-\ud7af]+")


def _sanitize_chat_text(text: str) -> str:
    cleaned = _STRAY_TAG_RE.sub("", text or "")
    cleaned = _FOREIGN_SCRIPT_RE.sub("", cleaned)
    return cleaned


def _history_messages(raw: list[dict] | None) -> list[dict[str, str]]:
    messages: list[dict[str, str]] = []
    for item in (raw or [])[-4:]:
        if not isinstance(item, dict):
            continue
        role = str(item.get("role") or "").strip().lower()
        content = _sanitize_chat_text(str(item.get("content") or "").strip())
        if role in {"user", "assistant"} and content:
            messages.append({"role": role, "content": content[:350]})
    return messages


def _plain_chat_answer(raw: str | None) -> str:
    text = (raw or "").strip()
    text = re.sub(r"<think>.*?</think>", " ", text, flags=re.DOTALL | re.IGNORECASE)
    text = text.replace("<think>", " ").replace("</think>", " ")
    text = _sanitize_chat_text(text).strip()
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


_ALLOWED_Q_TYPES = {"mcq", "true_false", "short_answer", "essay"}
_DIFFICULTY_AR = {"easy": "سهل", "medium": "متوسط", "hard": "صعب"}
_TYPE_AR = {
    "mcq": "اختيار من متعدد (4 اختيارات)",
    "true_false": "صح أو خطأ",
    "short_answer": "إجابة قصيرة",
    "essay": "مقالي تحليلي",
}


def _normalize_qtype(raw: object, fallback: str = "mcq") -> str:
    if not isinstance(raw, str):
        return fallback
    val = raw.strip().casefold().replace("-", "_").replace(" ", "_")
    aliases = {
        "multiple_choice": "mcq",
        "choice": "mcq",
        "tf": "true_false",
        "true/false": "true_false",
        "short": "short_answer",
        "essay_question": "essay",
        "open": "essay",
    }
    val = aliases.get(val, val)
    return val if val in _ALLOWED_Q_TYPES else fallback


def _normalize_difficulty(raw: object, fallback: str = "medium") -> str:
    if not isinstance(raw, str):
        return fallback
    val = raw.strip().casefold()
    ar = {"سهل": "easy", "متوسط": "medium", "صعب": "hard"}
    val = ar.get(val, val)
    return val if val in {"easy", "medium", "hard"} else fallback


def _allocate_marks(total: float, count: int) -> list[float]:
    if count <= 0:
        return []
    base = round(total / count, 2)
    marks = [base] * (count - 1)
    marks.append(round(max(0.5, total - sum(marks)), 2))
    return marks


def _build_exam_slots(body: ExamGenerateRequest) -> list[tuple[str, str]]:
    easy = max(0, int(body.easyCount or 0))
    medium = max(0, int(body.mediumCount or 0))
    hard = max(0, int(body.hardCount or 0))
    if easy + medium + hard > 0:
        difficulties = (["easy"] * easy) + (["medium"] * medium) + (["hard"] * hard)
        difficulties = difficulties[:50]
    else:
        count = body.questionCount
        e = max(1, count // 3) if count >= 3 else (1 if count == 1 else 1)
        h = max(0, count // 4) if count >= 4 else 0
        m = max(0, count - e - h)
        difficulties = (["easy"] * e) + (["medium"] * m) + (["hard"] * h)

    raw_types = [_normalize_qtype(t, "") for t in (body.questionTypes or [])]
    qtypes = [t for t in raw_types if t]
    if not qtypes:
        qtypes = ["mcq", "essay"]

    return [(diff, qtypes[idx % len(qtypes)]) for idx, diff in enumerate(difficulties)]


def _extract_json_payload(raw: str) -> dict:
    cleaned = re.sub(r"<think>.*?</think>", " ", raw or "", flags=re.DOTALL | re.IGNORECASE).strip()
    cleaned = re.sub(r"^```(?:json)?\s*|\s*```$", "", cleaned, flags=re.IGNORECASE | re.MULTILINE).strip()
    try:
        parsed = json.loads(cleaned)
        if isinstance(parsed, dict):
            return parsed
    except json.JSONDecodeError:
        pass
    start = cleaned.find("{")
    end = cleaned.rfind("}")
    if start != -1 and end > start:
        try:
            parsed = json.loads(cleaned[start:end + 1])
            if isinstance(parsed, dict):
                return parsed
        except json.JSONDecodeError:
            pass
    raise AssessmentGenerationError("تعذر قراءة صيغة الامتحان من الموديل. حاول تاني.")


async def generate_structured_exam_async(body: ExamGenerateRequest, source: str) -> dict:
    slots = _build_exam_slots(body)
    target_count = len(slots)
    slot_lines = "\n".join(
        f"{idx}. الصعوبة: {_DIFFICULTY_AR[diff]} ({diff}) — النوع: {_TYPE_AR[qtype]} ({qtype})"
        for idx, (diff, qtype) in enumerate(slots, start=1)
    )
    has_notes = bool(source)
    material_text = ""
    if has_notes:
        chunks = _retrieve_material(source, f"{body.subject} {body.topic}")
        material_text = "\n\n".join(chunk.content for chunk in chunks)[:7500]

    source_instruction = (
        f"المادة العلمية من مذكرات المجموعة:\n{material_text}"
        if has_notes
        else f"لا توجد مذكرات مرفوعة بعد؛ اكتب أسئلة دقيقة ومنطقية ومتوافقة مع المنهج في مادة ({body.subject.strip()}) وموضوع ({body.topic.strip()})."
    )
    extra = f"\nتعليمات المعلم: {body.instructions.strip()}" if body.instructions and body.instructions.strip() else ""

    system_prompt = (
        "أنت Volt IQ، خبير وضع الامتحانات للمناهج المصرية على منصة EduCore.\n"
        "أنشئ امتحاناً علمياً دقيقاً ومنطقياً وخالياً من التكرار أو الحشو بصيغة JSON فقط بدون أي نص خارجي.\n"
        "الهيكل المطلوب:\n"
        '{"title":"عنوان الامتحان","instructions":"تعليمات مختصرة","questions":[{"text":"نص السؤال","questionType":"mcq|true_false|short_answer|essay","difficulty":"easy|medium|hard","options":["اختيار 1","اختيار 2","اختيار 3","اختيار 4"],"answerKey":"الإجابة الصحيحة"}]}\n'
        "مثال مصغر للدقة العلمية واللغوية:\n"
        '{"title":"امتحان الأحياء - البناء الضوئي","instructions":"اختر الإجابة الدقيقة.","questions":[{"text":"أين تحدث التفاعلات الضوئية في البلاستيدة الخضراء؟","questionType":"mcq","difficulty":"easy","options":["أغشية الثايلاكويد (الجرانا)","الستروما","الميتوكوندريا","النوية"],"answerKey":"أغشية الثايلاكويد (الجرانا)"}]}\n'
        "قواعد صارمة:\n"
        "- التزم بالعدد الإجمالي للأسئلة وتوزيع الصعوبة والنوع المطلوب بالضبط، واستخدم مصطلحات عربية علمية سليمة.\n"
        "- في mcq: اكتب 4 اختيارات متقاربة ومنطقية بدون حروف (أ/ب/ج/د)، واجعل answerKey مطابقاً لأحد الاختيارات حرفياً.\n"
        '- في true_false: options = ["صح", "خطأ"] وanswerKey إما "صح" أو "خطأ".\n'
        "- في essay أو short_answer: اجعل options = [] واكتب إجابة نموذجية واضحة ومختصرة في answerKey."
    )
    user_prompt = (
        f"المادة: {body.subject.strip()}\n"
        f"الموضوع: {body.topic.strip()}\n"
        f"عدد الأسئلة المطلوب بالضبط: {target_count}{extra}\n\n"
        f"توزيع الأسئلة المطلوب:\n{slot_lines}\n\n"
        f"{source_instruction}"
    )

    generator = OpenRouterGenerator(model_id=settings.active_chat_model)
    max_tokens = min(2800, max(750, target_count * 210))
    raw = await generator.generate(
        [
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": user_prompt},
        ],
        max_tokens=max_tokens,
        temperature=0.25,
        num_ctx=4096,
        repeat_penalty=1.08,
        response_format={"type": "json_object"},
    )
    parsed = _extract_json_payload(raw)
    raw_questions = parsed.get("questions")
    if not isinstance(raw_questions, list) or not raw_questions:
        raise AssessmentGenerationError("الموديل لم يُرجع أسئلة صالحة.")

    marks = _allocate_marks(body.totalMarks, min(len(raw_questions), target_count))
    normalized_questions = []
    for idx, item in enumerate(raw_questions[:target_count]):
        expected_diff, expected_type = slots[idx]
        if not isinstance(item, dict):
            continue
        text = str(item.get("text") or item.get("question_text") or "").strip()
        if not text:
            continue
        qtype = _normalize_qtype(item.get("questionType") or item.get("question_type"), expected_type)
        diff = _normalize_difficulty(item.get("difficulty"), expected_diff)
        raw_options = item.get("options")
        options: list[str] = []
        if qtype == "mcq":
            if isinstance(raw_options, list):
                options = [
                    str(opt.get("text") if isinstance(opt, dict) else opt).strip()
                    for opt in raw_options
                    if str(opt.get("text") if isinstance(opt, dict) else opt).strip()
                ][:4]
            while len(options) < 4:
                options.append(f"اختيار {len(options) + 1}")
        elif qtype == "true_false":
            options = ["صح", "خطأ"]

        answer_key = str(item.get("answerKey") or item.get("answer_key") or item.get("correct_answer") or "").strip()
        if qtype == "mcq" and options and answer_key not in options:
            # Match letter A/B/C/D or أ/ب/ج/د if returned
            letter_idx = {"a": 0, "b": 1, "c": 2, "d": 3, "أ": 0, "ب": 1, "ج": 2, "د": 3}.get(answer_key.casefold())
            answer_key = options[letter_idx] if letter_idx is not None and letter_idx < len(options) else options[0]
        elif qtype == "true_false":
            answer_key = "خطأ" if any(w in answer_key.casefold() for w in ("خطا", "خطأ", "false", "لا")) else "صح"

        normalized_questions.append({
            "text": text,
            "marks": marks[idx] if idx < len(marks) else round(body.totalMarks / target_count, 2),
            "questionType": qtype,
            "difficulty": diff,
            "options": options,
            "answerKey": answer_key or "إجابة نموذجية متروكة للمعلم",
        })

    if not normalized_questions:
        raise AssessmentGenerationError("لم يتم توليد أسئلة صالحة.")

    # Re-balance marks cleanly if fewer items came back
    final_marks = _allocate_marks(body.totalMarks, len(normalized_questions))
    for i, m in enumerate(final_marks):
        normalized_questions[i]["marks"] = m

    title = str(parsed.get("title") or "").strip() or f"امتحان {body.subject.strip()} — {body.topic.strip()}"
    instructions_val = parsed.get("instructions")
    if isinstance(instructions_val, list):
        instructions_str = "\n".join(str(x).strip() for x in instructions_val if str(x).strip()) or None
    else:
        instructions_str = str(instructions_val).strip() if isinstance(instructions_val, str) and instructions_val.strip() else None

    return {
        "title": title,
        "instructions": instructions_str or (body.instructions.strip() if body.instructions else None),
        "groundedInNotes": has_notes,
        "questions": normalized_questions,
    }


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
    # caller expects it to be based on course material unless explicitly opted in.
    source = (body.sourceMaterial or "").strip()
    if not source and not body.allowGeneralKnowledge:
        return _error(
            422,
            "SOURCE_MATERIAL_REQUIRED",
            "sourceMaterial is required so the exam is grounded in course material.",
        )

    use_structured = (
        body.easyCount is not None
        or body.mediumCount is not None
        or body.hardCount is not None
        or body.questionTypes is not None
        or body.allowGeneralKnowledge
    )

    if use_structured:
        try:
            payload = await generate_structured_exam_async(body, source)
        except AssessmentGenerationError as exc:
            logger.warning("Structured exam generation rejected: %s", exc)
            return _error(502, "AI_GENERATION_FAILED", str(exc))
        except Exception:
            logger.exception("Structured exam generation failed")
            return _error(502, "AI_GENERATION_FAILED", "خدمة الذكاء الاصطناعي لم تتمكن من توليد الامتحان.")

        return {
            "json": json.dumps(payload, ensure_ascii=False),
            "model": settings.active_chat_model,
            "promptTokens": 0,
            "completionTokens": 0,
            "costUsd": 0,
        }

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
    source = (body.sourceMaterial or "").strip()[:18000]
    subject = (body.subject or "عام").strip()
    audience = str(body.audience or "").strip().lower()
    role = UserRole.STUDENT if audience == "student" else UserRole.TEACHER
    quiz = _is_quiz_request(question)

    cache_key: str | None = None
    if not body.history:
        src_hash = hashlib.sha256(source.encode("utf-8")).hexdigest()[:16]
        cache_key = f"{audience}:{subject}:{question}:{src_hash}:{settings.active_chat_model}"
        cached = _CHAT_CACHE.get(cache_key)
        if cached and (monotonic() - cached[0]) < _CHAT_CACHE_TTL:
            return cached[1]

    results = _retrieve_material(source, question) if source else []
    messages = build_messages(
        role,
        question,
        results,
        chat_history=_history_messages(body.history),
    )
    if subject and subject != "عام":
        messages[0]["content"] += f"\nالمادة: {subject}."
    try:
        generator = OpenRouterGenerator(model_id=settings.active_chat_model)
        chat_ctx = 4096 if len(source) > 2500 else 1536
        max_tok = 220 if (quiz or len(source) > 2500) else 160
        answer = await generator.generate(
            messages,
            max_tokens=max_tok,
            temperature=0.15,
            num_ctx=chat_ctx,
            repeat_penalty=1.12,
        )
    except Exception:
        logger.exception("Grounded chat failed")
        return _error(502, "AI_CHAT_FAILED", "Volt IQ مش قادر يرد دلوقتي. تأكد إن الخدمة المحلية شغالة.")

    text = _plain_chat_answer(answer)
    if not text:
        text = "مش ماسك الجملة كويس. قولّي تاني بصيغة تانية؟"
    elif quiz and "؟" not in text:
        text = _quiz_fallback("\n".join(item.content for item in results))

    response_payload = {"answer": text, "model": "Volt IQ"}
    if cache_key is not None:
        now = monotonic()
        if len(_CHAT_CACHE) >= _CHAT_CACHE_MAX:
            expired = [k for k, (ts, _) in _CHAT_CACHE.items() if now - ts >= _CHAT_CACHE_TTL]
            for k in expired:
                del _CHAT_CACHE[k]
            if len(_CHAT_CACHE) >= _CHAT_CACHE_MAX:
                _CHAT_CACHE.clear()
        _CHAT_CACHE[cache_key] = (now, response_payload)
    return response_payload


@router.post("/chat/stream")
async def grounded_chat_stream(
    body: ChatAskRequest,
    x_internal_api_key: str | None = Header(default=None),
):
    try:
        verify_internal_key(x_internal_api_key)
    except InternalApiError as exc:
        return _error(exc.status, exc.code, exc.message)

    question = body.question.strip()
    source = (body.sourceMaterial or "").strip()[:18000]
    subject = (body.subject or "عام").strip()
    audience = str(body.audience or "").strip().lower()
    role = UserRole.STUDENT if audience == "student" else UserRole.TEACHER
    quiz = _is_quiz_request(question)

    results = _retrieve_material(source, question) if source else []
    messages = build_messages(
        role,
        question,
        results,
        chat_history=_history_messages(body.history),
    )
    if subject and subject != "عام":
        messages[0]["content"] += f"\nالمادة: {subject}."

    async def event_stream():
        generator = OpenRouterGenerator(model_id=settings.active_chat_model)
        chat_ctx = 4096 if len(source) > 2500 else 1536
        max_tok = 220 if (quiz or len(source) > 2500) else 160
        try:
            async for chunk in generator.generate_stream(
                messages,
                max_tokens=max_tok,
                temperature=0.15,
                num_ctx=chat_ctx,
                repeat_penalty=1.12,
            ):
                clean = _sanitize_chat_text(chunk.replace("<think>", "").replace("</think>", ""))
                if clean:
                    yield f"data: {json.dumps({'token': clean}, ensure_ascii=False)}\n\n"
            yield f"data: {json.dumps({'done': True, 'model': 'Volt IQ'}, ensure_ascii=False)}\n\n"
        except Exception:
            logger.exception("Grounded chat stream failed")
            yield f"data: {json.dumps({'error': 'Volt IQ مش قادر يرد دلوقتي.'}, ensure_ascii=False)}\n\n"

    return StreamingResponse(
        event_stream(),
        media_type="text/event-stream",
        headers={"Cache-Control": "no-cache", "X-Accel-Buffering": "no"},
    )
