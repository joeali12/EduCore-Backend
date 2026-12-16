# Handoff — تيم الـ AI

**فرع الباك إند:** `version-1`  
https://github.com/joeali12/EduCore-Backend/tree/version-1  

**خدمة الـ AI:** `educore-ai-service/` على نفس الفرع — كويز الطالب + تلميح + توليد grounded.

**الهدف:** الحفاظ على التقسيمة B2: مسودة امتحان المدرس عبر `.NET` S2S، والكويز/التلميح على AI-Final فقط.

---

## الأولويات (بالترتيب)

1. **P0 —** الإبقاء على `/api/ai/exams/generate` كعقد S2S للـ .NET (`X-Internal-API-Key`) مع دعم **`sourceMaterial`**
2. **P0 —** ملكية كاملة لمسار الطالب: quiz + hint (`/chat` mode=hint، `/student/exams/.../hint`) — **مش** على .NET
3. **P1 —** جودة grounding من كتاب/مقطع (مثل Prep 2 English) بدون تسريب إجابات في وضع التلميح
4. **P1 —** توثيق التشغيل المحلي + مفاتيح S2S + عدم خلط DB/هويات مع .NET
5. **P2 —** تحسينات UX Streamlit/API للامتحان من المستند + coach hints

---

## التقسيمة (ملكية واضحة)

| الجزء | المالك | ملاحظات |
|---|---|---|
| Queue / review / approve مسودة امتحان | **.NET** `AiService` + worker | `POST /api/v1/ai/exams`, jobs, review |
| استدعاء النموذج لتوليد المسودة | **AI-Final** S2S | `POST /api/ai/exams/generate` |
| نص grounding للكتاب/الدرس | حقل **`sourceMaterial`** | **مطلوب** — فاضي = 422 `SOURCE_MATERIAL_REQUIRED` |
| كويز تفاعلي للطالب | **AI-Final فقط** | هوية/مشروع AI منفصل |
| تلميح / coach بدون كشف الإجابة | **AI-Final فقط** | `mode=hint` |

---

## ما هو `SourceMaterial`؟

نص مطلوب (مقطع كتاب/درس) يمر مع طلب التوليد عشان الأسئلة تبقى مبنية على المحتوى.

**المسار (.NET → AI-Final):**

```text
CreateAiExamRequest.SourceMaterial
  → AiService يخزّنه في AiJob.InputJson (sourceMaterial)
  → Worker → HttpAiProvider
  → POST /api/ai/exams/generate
       { subject, topic, questionCount, totalMarks, instructions, sourceMaterial }
  → generate_assessment(..., source_material=…)
```

مرجع: `docs/BACKEND_INTEGRATION.md` في AI-Final، و`DEMO-1.md` في الباك إند.  
Harness محلي: `scripts/demo_book_quiz_hint.py` في AI-Final.

---

## المطلوب منكم بالتفصيل

1. **ثبتوا عقد S2S:** الاستجابة بالشكل اللي `AiExamOutputParser` في .NET متوقعه  
   (`title`, `instructions`, `questions[{text,marks,answerKey}]`).
2. **امتحنوا grounding:** طلب فيه `sourceMaterial` يعطي أسئلة مرتبطة بالنص؛ طلب فاضي لازم 422.
3. **امتحنوا التلميح:** `mode=hint` / hint endpoint **ما يكشفش** `answerKey`.
4. **متضيفوش** APIs كويز طالب على ريبو الـ .NET في المرحلة دي.
5. **متشاركوش** قاعدة بيانات أو memberships مع .NET — هويات منفصلة متعمدة.

### تشغيل مختصر

- `docker compose up --build -d` على `version-1` يشغّل `.NET` (API `:8082` → `http://host.docker.internal:8000`)
- شغّل `educore-ai-service` على الهوست `:8000` بمفتاح `educore_ai_local_only`
- Ollama على الهوست `:11434` (الموديل `qwen3-vl:2b-instruct-q4_K_M`)
- Smoke: `POST /api/v1/ai/exams` ثم `GET /api/v1/ai/jobs/{id}`

---

## تنسيق مع الفرق

- **فرونت:** مسودة امتحان عبر `.NET`؛ شاشات كويز/تلميح الطالب تتوجّه لـ AI-Final (أو تُبنى لاحقًا ضده)
- **داتابيس:** مش مطلوب منكم Teacher role — ده شغل DB؛ أنتم على محتوى/توليد/تلميح

---

## رسالة جاهزة للإرسال

```

باك إند الشغل على فرع: last-demo
https://github.com/joeali12/EduCore-Backend/tree/last-demo

الهاندوف الخاص بكم:
demos/share/HANDOFF-AI.md
(وكمان docs/BACKEND_INTEGRATION.md في EduCore-AI-Final)

التقسيمة المعتمدة:
- .NET: طابور/مراجعة مسودة امتحان المدرس فقط
- AI-Final S2S: POST /api/ai/exams/generate مع دعم sourceMaterial (نص الكتاب/الدرس للـ grounding)
- AI-Final فقط: كويز الطالب + التلميح (mode=hint) — مش على الـ .NET

المطلوب منكم:
1) تثبيت عقد S2S + grounding عبر sourceMaterial
2) ضمان إن وضع التلميح ما يكشفش الإجابة
3) الإبقاء على فصل الهويات/DB عن الباك إند

Smoke محلي: scripts/demo_book_quiz_hint.py
```
