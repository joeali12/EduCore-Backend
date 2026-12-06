import unittest
import uuid
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch

from educore.database.models import UserRole
from educore.rag.retriever import RetrievalResult
from educore.services.chat_service import (
    ChatService,
    _answer_language,
    _topic_fragment_request,
)


class ChatGroundingTests(unittest.IsolatedAsyncioTestCase):
    def test_topic_fragments_become_explicit_explanations_in_their_language(self):
        self.assertEqual(
            _topic_fragment_request("about Machine Learning"),
            "Explain the concept of Machine Learning using only the uploaded course sources.",
        )
        self.assertEqual(
            _topic_fragment_request("Machine Learning"),
            "Explain the concept of Machine Learning using only the uploaded course sources.",
        )
        self.assertEqual(
            _topic_fragment_request("عن التعلم الآلي"),
            "اشرح مفهوم التعلم الآلي اعتمادًا على محتوى المصادر المرفوعة فقط.",
        )
        self.assertIsNone(_topic_fragment_request("What is Machine Learning?"))
        self.assertEqual(_answer_language("about Machine Learning", None), "English")
        self.assertIn("Arabic", _answer_language("اشرح Machine Learning", None))

    def _service_with_session(self, source):
        chat_session = SimpleNamespace(
            project_id=uuid.uuid4(),
            user_id=uuid.uuid4(),
            section=UserRole.STUDENT,
            pending_external_question=None,
            pending_response_mode=None,
        )
        service = ChatService(session=object())
        service.chat_repo = SimpleNamespace(
            get_by_id=AsyncMock(return_value=chat_session)
        )
        service.message_repo = SimpleNamespace(
            get_recent_history=AsyncMock(return_value=[]),
            create=AsyncMock(return_value=SimpleNamespace(id=uuid.uuid4())),
        )
        service._retrieve_query_variants = AsyncMock(return_value=[source])
        return service, chat_session

    async def test_unrelated_retrieved_chunks_return_a_documents_only_answer(self):
        question = "What is quantum entanglement?"
        source = RetrievalResult(
            document_id=str(uuid.uuid4()),
            document_name="machine-learning.pdf",
            page_number=1,
            content="Machine learning lets a model learn patterns from data.",
            similarity=0.72,
        )
        service, chat_session = self._service_with_session(source)
        service.generator.generate_stream = AsyncMock()

        with (
            patch(
                "educore.services.chat_service.StudentLearningService"
            ) as student_service,
            patch(
                "educore.services.chat_service.needs_contextual_rewrite",
                return_value=False,
            ),
        ):
            student_service.return_value.answer_student_question = AsyncMock(
                return_value=None
            )
            events = [
                event
                async for event in service.ask(uuid.uuid4(), question)
            ]

        answer = next(
            event["data"]
            for event in events
            if event["event"] == "delta"
        )
        metadata = next(
            event["data"]
            for event in events
            if event["event"] == "meta"
        )
        self.assertIn("uploaded course files", answer)
        self.assertIn("Upload a source", answer)
        self.assertEqual(metadata["citations"], [])
        self.assertIsNone(chat_session.pending_external_question)
        self.assertIsNone(chat_session.pending_response_mode)
        service.generator.generate_stream.assert_not_called()

    async def test_supported_answer_is_deduplicated_and_cites_retrieved_page(self):
        source = RetrievalResult(
            document_id=str(uuid.uuid4()),
            document_name="machine-learning.pdf",
            page_number=2,
            content="Machine learning lets a model learn patterns from data.",
            similarity=0.72,
            chunk_id=str(uuid.uuid4()),
        )
        service, _ = self._service_with_session(source)
        service.message_repo.get_recent_history = AsyncMock(return_value=[
            {"role": "user", "content": "I want to ask about SVM"},
            {"role": "assistant", "content": "No matching course source was found."},
        ])
        generation_calls = []

        async def repeated_answer(messages, **kwargs):
            generation_calls.append((messages, kwargs))
            yield "Machine learning learns patterns from data. "
            yield "Machine learning learns patterns from data."

        service.generator.generate_stream = repeated_answer

        with (
            patch(
                "educore.services.chat_service.StudentLearningService"
            ) as student_service,
            patch(
                "educore.services.chat_service.needs_contextual_rewrite",
                return_value=False,
            ),
            patch(
                "educore.services.chat_service.response_cache.get",
                return_value=None,
            ),
            patch(
                "educore.services.chat_service.semantic_response_cache.scope_key",
                return_value=("scope", None),
            ),
        ):
            student_service.return_value.answer_student_question = AsyncMock(
                return_value=None
            )
            events = [
                event
                async for event in service.ask(
                    uuid.uuid4(),
                    "about Machine Learning",
                )
            ]

        answer = next(
            event["data"]
            for event in events
            if event["event"] == "replace"
        )
        metadata = next(
            event["data"]
            for event in events
            if event["event"] == "meta"
        )
        self.assertEqual(answer, "Machine learning learns patterns from data.")
        self.assertEqual(metadata["citations"][0]["document_name"], "machine-learning.pdf")
        self.assertEqual(metadata["citations"][0]["page_number"], 2)
        self.assertEqual(generation_calls[0][1]["max_tokens"], 600)
        self.assertEqual(generation_calls[0][1]["repeat_penalty"], 1.15)
        prompt = "\n".join(
            message["content"] for message in generation_calls[0][0]
        )
        self.assertIn(
            "Explain the concept of Machine Learning using only the uploaded course sources.",
            prompt,
        )
        self.assertNotIn("SVM", prompt)
        self.assertIn("Answer entirely in English.", prompt)
        self.assertIn("repeat the question", prompt)
        self.assertIn("3-6 concise sentences", prompt)
        self.assertIn("progress", [event["event"] for event in events])
        self.assertFalse(any(event["event"] == "delta" for event in events))
        self.assertNotIn(source.chunk_id, "\n".join(
            message["content"] for message in generation_calls[0][0]
        ))

    async def test_explicit_external_request_is_blocked_in_documents_only_mode(self):
        service, chat_session = self._service_with_session(None)
        chat_session.pending_external_question = "Explain support vector machines"
        chat_session.pending_response_mode = "study"
        service.generator.generate_stream = AsyncMock()

        events = [
            event
            async for event in service.ask(uuid.uuid4(), "yes")
        ]
        metadata = next(
            event["data"]
            for event in events
            if event["event"] == "meta"
        )
        answer = next(
            event["data"]
            for event in events
            if event["event"] == "delta"
        )
        self.assertIn("disabled", answer)
        self.assertEqual(metadata["citations"], [])
        self.assertIsNone(chat_session.pending_external_question)
        service.generator.generate_stream.assert_not_called()

    async def test_explicit_web_request_does_not_send_an_external_search(self):
        service, _ = self._service_with_session(None)
        service.generator.generate_stream = AsyncMock()

        events = [
            event
            async for event in service.ask(
                uuid.uuid4(),
                "Search the web for quantum entanglement.",
            )
        ]
        answer = next(
            event["data"]
            for event in events
            if event["event"] == "delta"
        )

        self.assertIn("External search is currently disabled", answer)
        service._retrieve_query_variants.assert_not_awaited()
        service.generator.generate_stream.assert_not_called()


if __name__ == "__main__":
    unittest.main()
