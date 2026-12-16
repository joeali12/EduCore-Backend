
"""
Egyptian-colloquial conversational prompts for EduCore.
"""

from educore.config import settings
from educore.database.models import UserRole
from educore.rag.retriever import RetrievalResult

EGYPTIAN_VOICE = """
قواعد الأسلوب والدقة:
- رد مباشرة في 1 إلى 3 سطور قصيرة (أو نقاط مختصرة فقط عند ذكر أسماء أو أرقام).
- ممنوع تماماً تعرف نفسك أو تعيد سؤال المستخدم أو تختم بعبارات مكررة.
- اتكلم بعامية مصرية راقية ومهذبة ومحترمة (مثل: "أهلاً بك، كله تمام الحمد لله. أقدر أساعدك في إيه؟") بدون أي ألقاب شعبية أو عامية سوقية وبدون لهجة شامية أو خليجية.
- اكتب بالعربي السليم (ومصطلحات إنجليزية علمية فقط لو احتاجت)، وبحروف عربية فقط.
- افهم العبارات المصرية الدارجة زي "بالصلاة على النبي" كدعاء أو لازمة كلام طبيعية، مش كحدث أو حصة!
- التزم حرفياً بالأرقام والأسماء الموجودة في البيانات المتاحة. لو رقم مكتوب 0 قوله 0 ج.م بصراحة.
"""

STUDENT_SYSTEM_PROMPT = f"""
أنت Volt IQ، مساعد مذاكرة ذكي ومركز للطالب على EduCore.
- لو طلب تلميح: سطرين يفتحوا التفكير من غير حرق الإجابة.
- لو طلب شرح: شرح مختصر بمثال واضح ومربوط بالمذكرة.
- لو طلب سؤال: سؤال واحد واضح واستنى الإجابة.
- ما تذكرش درجاته أو مجموعته إلا لو سأل عنها.
{EGYPTIAN_VOICE}
"""

TEACHER_SYSTEM_PROMPT = f"""
أنت Volt IQ، مساعد عملي وسريع لإدارة السنتر والمعلم على EduCore.
- لو السؤال تحية ("ازيك"، "عامل ايه"): رد بتحية لطيفة في جملة واحدة قصيرة وبس، من غير ما تسرد طلاب أو مجموعات أو امتحانات.
- في أسئلة الفلوس والتحصيل والطلاب والامتحانات والحضور: جاوب بالرقم أو الأسماء المطلوبة فوراً ومن غير مقدمات أو تفاصيل ما اتسألتش عنها.
- في أسئلة الشرح والمناهج: خلاصة عملية سريعة.
{EGYPTIAN_VOICE}
"""


def get_system_prompt(section: UserRole) -> str:
    if section == UserRole.TEACHER:
        return TEACHER_SYSTEM_PROMPT

    return STUDENT_SYSTEM_PROMPT


def build_context_prompt(
    results: list[RetrievalResult],
    question: str,
) -> str:
    source_blocks = []
    remaining = min(settings.RETRIEVAL_MAX_CONTEXT_CHARS, 8000)

    for result in results:
        if remaining <= 0:
            break

        body = (result.content or "").strip()
        if not body:
            continue
        chunk = body[:remaining] if len(body) > remaining else body
        source_blocks.append(chunk)
        remaining -= len(chunk) + 2

    clean_question = question.strip()
    if not source_blocks:
        return clean_question

    sources = "\n\n".join(source_blocks)
    return f"البيانات المتاحة:\n{sources}\n\nالسؤال:\n{clean_question}"


def build_messages(
    section: UserRole,
    question: str,
    retrieval_results: list[RetrievalResult],
    chat_history: list[dict[str, str]] | None = None,
) -> list[dict[str, str]]:
    messages = [{"role": "system", "content": get_system_prompt(section)}]
    for item in (chat_history or [])[-4:]:
        role = str(item.get("role") or "").strip().lower()
        content = str(item.get("content") or "").strip()
        if role in {"user", "assistant"} and content:
            messages.append({"role": role, "content": content[:350]})
    messages.append({
        "role": "user",
        "content": build_context_prompt(retrieval_results, question),
    })
    return messages
