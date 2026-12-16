"""Regression: Backend HttpAiProvider -> AI service exam-generation contract."""
import json

import pytest
from fastapi.testclient import TestClient

from educore.api import s2s
from educore.config import settings
from educore.main import app
from educore.teacher_ai.modules.assessment_generator.schemas import (
    AssessmentQuestion, AssessmentResult, Difficulty, GeneratedAssessment, QuestionType,
)

BODY = {"subject": "Biology", "topic": "Cell", "questionCount": 2, "totalMarks": 10,
        "instructions": None, "sourceMaterial": "Virellium-27 recovery rate is 83.6%."}
client = TestClient(app)


def _fake_generate(request, max_tokens, source):
    assert "Virellium-27" in source  # source reaches the generator
    qs = [AssessmentQuestion(question_number=i + 1, question_type=QuestionType.SHORT_ANSWER,
          difficulty=Difficulty.MEDIUM, question_text=f"Q{i+1}", marks=5, expected_answer="83.6%")
          for i in range(2)]
    r = AssessmentResult(title="Cell exam", instructions=["Answer all"], questions=qs,
                         total_marks=10, duration_minutes=10)
    sq = [q.model_copy(update={"expected_answer": None}) for q in qs]
    sr = r.model_copy(update={"questions": sq})
    return GeneratedAssessment(student_version=sr, teacher_version=r)


@pytest.fixture(autouse=True)
def key(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "k")


def test_endpoint_exists_and_matches_backend_shape(monkeypatch):
    monkeypatch.setattr(s2s, "generate_assessment", _fake_generate)
    r = client.post("/api/ai/exams/generate", json=BODY, headers={"X-Internal-API-Key": "k"})
    assert r.status_code == 200
    d = r.json()
    assert {"json", "model", "promptTokens", "completionTokens", "costUsd"} <= d.keys()
    payload = json.loads(d["json"])
    assert payload["questions"][0] == {"text": "Q1", "marks": 5.0, "answerKey": "83.6%"}


def test_rejects_bad_or_missing_key():
    assert client.post("/api/ai/exams/generate", json=BODY).status_code == 401
    assert client.post("/api/ai/exams/generate", json=BODY,
                       headers={"X-Internal-API-Key": "x"}).status_code == 401


def test_fails_closed_without_configured_key(monkeypatch):
    monkeypatch.setattr(settings, "INTERNAL_API_KEY", "")
    r = client.post("/api/ai/exams/generate", json=BODY, headers={"X-Internal-API-Key": "k"})
    assert r.status_code == 503 and r.json()["error_code"] == "S2S_DISABLED"


def test_requires_source_material_no_ungrounded_exam():
    r = client.post("/api/ai/exams/generate", json={**BODY, "sourceMaterial": "  "},
                    headers={"X-Internal-API-Key": "k"})
    assert r.status_code == 422 and r.json()["error_code"] == "SOURCE_MATERIAL_REQUIRED"


def test_structured_exam_supports_difficulty_mix_and_topic_generation(monkeypatch):
    async def _fake_generate_structured(self, messages, **kwargs):
        return json.dumps({
            "title": "امتحان الأحياء",
            "instructions": "أجب عن جميع الأسئلة",
            "questions": [
                {
                    "text": "أين توجد صبغة الكلوروفيل؟",
                    "questionType": "mcq",
                    "difficulty": "easy",
                    "options": ["البلاستيدات الخضراء", "الميتوكوندريا", "النواة", "الفجوة"],
                    "answerKey": "البلاستيدات الخضراء",
                },
                {
                    "text": "اشرح دور الضوء في البناء الضوئي.",
                    "questionType": "essay",
                    "difficulty": "hard",
                    "options": [],
                    "answerKey": "يوفر الطاقة اللازمة لتفاعل التمثيل الضوئي.",
                },
            ],
        }, ensure_ascii=False)

    monkeypatch.setattr(s2s.OpenRouterGenerator, "generate", _fake_generate_structured)
    r = client.post(
        "/api/ai/exams/generate",
        json={
            "subject": "الأحياء",
            "topic": "البناء الضوئي",
            "questionCount": 2,
            "totalMarks": 10,
            "easyCount": 1,
            "mediumCount": 0,
            "hardCount": 1,
            "questionTypes": ["mcq", "essay"],
            "allowGeneralKnowledge": True,
            "sourceMaterial": "",
        },
        headers={"X-Internal-API-Key": "k"},
    )
    assert r.status_code == 200
    payload = json.loads(r.json()["json"])
    assert payload["groundedInNotes"] is False
    assert len(payload["questions"]) == 2
    assert payload["questions"][0]["difficulty"] == "easy"
    assert payload["questions"][0]["questionType"] == "mcq"
    assert len(payload["questions"][0]["options"]) == 4
    assert payload["questions"][1]["difficulty"] == "hard"
    assert payload["questions"][1]["questionType"] == "essay"
    assert sum(q["marks"] for q in payload["questions"]) == 10.0
