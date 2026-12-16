import unittest
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch

from educore.config import settings
from educore.database.models import UserRole
from educore.rag.generator import OpenRouterGenerator, _groq_reasoning_effort
from educore.rag.prompts import build_messages
from educore.rag.retriever import RetrievalResult
from educore.rag.validator import EvidenceValidator, extract_sentences
from educore.services.chat_service import _remove_repeated_sentences


class RagPipelineTests(unittest.IsolatedAsyncioTestCase):
    async def test_ollama_stream_forwards_repeat_penalty(self):
        async def response_stream():
            yield SimpleNamespace(
                choices=[
                    SimpleNamespace(
                        delta=SimpleNamespace(content="Grounded answer.")
                    )
                ]
            )

        create = AsyncMock(return_value=response_stream())
        client = SimpleNamespace(
            chat=SimpleNamespace(completions=SimpleNamespace(create=create))
        )
        with (
            patch.object(settings, "AI_PROVIDER", ""),
            patch.object(settings, "LLM_PROVIDER", "ollama"),
            patch("educore.rag.generator.create_async_client", return_value=client),
        ):
            chunks = [
                chunk
                async for chunk in OpenRouterGenerator().generate_stream(
                    [{"role": "user", "content": "Explain RL."}],
                    repeat_penalty=1.15,
                )
            ]

        self.assertEqual(chunks, ["Grounded answer."])
        self.assertEqual(
            create.await_args.kwargs["extra_body"]["options"]["repeat_penalty"],
            1.15,
        )

    async def test_groq_generator_does_not_send_reasoning_effort(self):
        response = SimpleNamespace(
            choices=[SimpleNamespace(message=SimpleNamespace(content="ready"))],
            usage=SimpleNamespace(total_tokens=4),
        )
        client = SimpleNamespace(
            chat=SimpleNamespace(
                completions=SimpleNamespace(create=AsyncMock(return_value=response))
            )
        )
        with (
            patch.object(settings, "LLM_PROVIDER", "groq"),
            patch("educore.rag.generator.create_async_client", return_value=client),
        ):
            answer = await OpenRouterGenerator(
                model_id="groq/llama-3.1-8b-instant", reasoning_effort="medium"
            ).generate([{"role": "user", "content": "Reply ready"}], reasoning_effort="none")

        self.assertEqual(answer, "ready")
        request = client.chat.completions.create.await_args.kwargs
        self.assertNotIn("reasoning_effort", request)
        self.assertEqual(request["model"], "groq/llama-3.1-8b-instant")

    def test_groq_reasoning_effort_never_sends_unsupported_none(self):
        self.assertEqual(_groq_reasoning_effort("none", "medium"), "low")
        self.assertEqual(_groq_reasoning_effort("high", "low"), "high")

    def test_validator_splits_arabic_sentence_terminators(self):
        sentences = extract_sentences("الشمس مصدر للطاقة. النباتات تصنع الغذاء؟ الماء مهم۔")
        self.assertEqual(len(sentences), 3)
        self.assertTrue(sentences[1].endswith("؟"))
        self.assertTrue(sentences[2].endswith("۔"))

    async def test_evidence_validator_matches_compound_topic_and_rejects_unrelated_query(self):
        source = SimpleNamespace(
            content="Machine Learning (ML) lets a model learn patterns from data."
        )
        validator = EvidenceValidator()

        supported = await validator.validate("عايزك تشرحلي machinelearning", [source])
        supported_acronym = await validator.validate(
            "I need to ask about ML", [source]
        )
        unsupported = await validator.validate("Explain quantum entanglement", [source])
        unsupported_detail = await validator.validate(
            "Explain the impact of machine learning on students",
            [source],
        )

        self.assertEqual(supported, "SUPPORTED")
        self.assertEqual(supported_acronym, "SUPPORTED")
        self.assertEqual(unsupported, "NOT_SUPPORTED")
        self.assertEqual(unsupported_detail, "NOT_SUPPORTED")

    def test_rag_prompt_does_not_expose_internal_chunk_ids(self):
        source = RetrievalResult(
            document_id="document-id",
            document_name="lecture.pdf",
            page_number=1,
            content="Machine learning learns patterns from data.",
            similarity=0.8,
            chunk_id="internal-chunk-id",
        )
        messages = build_messages(UserRole.STUDENT, "Explain machine learning", [source])
        prompt = "\n".join(message["content"] for message in messages)

        self.assertNotIn("internal-chunk-id", prompt)
        self.assertNotIn("[chunk:", prompt)
        self.assertIn("Machine learning learns patterns from data.", prompt)

    def test_repeated_generated_sentences_are_removed(self):
        answer = (
            "Machine learning learns from data. "
            "Machine learning learns from data. "
            "Machine learning learns from data."
        )

        self.assertEqual(
            _remove_repeated_sentences(answer),
            "Machine learning learns from data.",
        )

    def test_runaway_repeated_phrases_are_cut_off_at_the_first_loop(self):
        answer = (
            "Reinforcement learning improves through feedback. "
            + "The agent chooses an action and the environment responds, " * 8
        )

        self.assertEqual(
            _remove_repeated_sentences(answer),
            "Reinforcement learning improves through feedback.",
        )

    async def test_malformed_supported_status_fails_closed(self):
        response = SimpleNamespace(
            choices=[SimpleNamespace(message=SimpleNamespace(
                content='{"status":"SUPPORTED","evidence":['
            ))]
        )
        client = SimpleNamespace(
            chat=SimpleNamespace(
                completions=SimpleNamespace(create=AsyncMock(return_value=response))
            )
        )
        with patch("educore.rag.validator.create_async_client", return_value=client):
            validator = EvidenceValidator(model_id="test-model")
            status = await validator.validate(
                "What does the source explain?",
                [SimpleNamespace(content="Photosynthesis converts light energy into chemical energy.")],
            )

        self.assertEqual(status, "NOT_SUPPORTED")
