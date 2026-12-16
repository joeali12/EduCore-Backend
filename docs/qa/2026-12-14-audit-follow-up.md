# متابعة تدقيق 2026-12-14

لا شهادة إطلاق. ما يلي يغلق جزءًا من الـfindings على الشجرة الحالية دون حذف تغييرات المستخدم ودون `down -v` أو نشر.

## حالة كل finding

| Finding | الحالة | الدليل |
|---|---|---|
| P0 FastAPI `/api` بلا هوية | **مُغلق في الكود** | `require_actor` على راوتر `/api` عدا health/status. `GET /api/users` يعيد 403. المفتاح الداخلي fail-closed. اختبارات سلبية في `educore-ai-service/tests/test_public_api_auth.py` (14 passed مع اختبارات S2S). |
| P1 TS6133 `setSearch` | **مُغلق** | حقل بحث مربوط في `web/src/pages/RoleWorkspacePage.tsx`. `npm run build` نجح (`tsc -b && vite build`). |
| P1 NuGet Bcl.Memory / Cbor 9.0.0 | **مُغلق على NuGet audit** | تثبيت مركزي `Microsoft.Bcl.Memory` و`System.Formats.Cbor` **10.0.16**. `dotnet list EduCore.slnx package --vulnerable --include-transitive` بلا حزم ضعيفة. |
| P1 JWT في localStorage | **قرار موثّق، غير مكسور** | الإبقاء على العقد الحالي. المخاطر وCSP في `docs/qa/session-jwt-localstorage.md` و`web/index.html`. |
| P1 ManagedAccounts preview | **مُغلق كـPreview** | يظهر فقط إذا `VITE_PREVIEW_ACCOUNTS=true`. الافتراضي API يستخدم `RoleWorkspacePage`. لا عقد Backend مرتجل. |
| P1 MiniLM vs multilingual | **لم يُبدَّل النموذج** | الإبقاء على `all-MiniLM-L6-v2` / 384. توثيق RAG وليس تدريب. مجموعة تقييم اصطناعية + baseline lexical. |
| P1 تعارض compose postgres/5432 | **مُغلق في الملفات** | AI: `educore-ai-postgres` على `127.0.0.1:5436`، Redis 6380، Rabbit 5673. الجذر يبقى `educore-postgres:5435`. التوثيق: `docs/qa/local-compose.md`. لم يُشغَّل `down -v`. |
| P2 تقييم RAG حديث | **جزئي** | `docs/qa/rag-eval/dataset.json` و`scripts/eval_rag.py`: Recall@k=1.0 وMRR=1.0 **lexical فقط**. لا قياس dense/Ollama/OCR في هذه الجولة. |
| P2 Docker/Testcontainers/RLS حي | **مانع تحقق** | Docker daemon غير متصل (`docker.sock` غير موجود). لم تُعتبر النتيجة PASS. |

## ملفات عُدّلت لهذه الجولة (نطاق مقصود)

- `educore-ai-service/educore/api/access.py` (جديد)
- `educore-ai-service/educore/api/routes.py`, `main.py`, `config.py`, `services/chat_service.py`
- `educore-ai-service/tests/test_public_api_auth.py`, `scripts/eval_rag.py`
- `educore-ai-service/docker-compose.yml`, `.env.example`, `README.md`, `docs/AI_MODELS.md`
- `web/src/pages/RoleWorkspacePage.tsx`, `WorkspacePage.tsx`, `ManagedAccountsPage.tsx`, `token-store.ts`, `index.html`, `.env.example`, `vite-env.d.ts`
- `Directory.Packages.props`
- `src/EduCore.Infrastructure/Services/StudentService.cs` (استخدام `NumberSequence` المحقون)
- `docs/qa/local-compose.md`, `session-jwt-localstorage.md`, `rag-eval/`, هذا الملف

تغييرات المستخدم السابقة (رفع الملفات، Auth الطلاب، F6، AiService، rls.sql، إلخ) بقيت في الشجرة. لم يُعمل checkout/reset.

## أوامر ونتائج

```
# واجهة
cd web && npm run build
# نجح: tsc -b && vite build، 65 modules

# Python auth + S2S (venv موجود لخدمة AI أخرى على الجهاز؛ لا يوجد .venv داخل هذا المستودع)
PYTHONPATH=educore-ai-service python -m pytest educore-ai-service/tests/test_public_api_auth.py educore-ai-service/tests/test_s2s_exam_contract.py -q
# 14 passed

# تقييم lexical
python educore-ai-service/scripts/eval_rag.py
# recall_at_k 1.0, mrr 1.0, method lexical-overlap-baseline

# .NET
export PATH="$HOME/.dotnet:$PATH"
dotnet restore EduCore.slnx
dotnet list EduCore.slnx package --vulnerable --include-transitive
# لا حزم ضعيفة
dotnet build src/EduCore.Infrastructure/EduCore.Infrastructure.csproj -c Release --no-restore
# 0 Warning(s) 0 Error(s)
```

## ما لم يُشغَّل (ليس PASS)

- `dotnet test EduCore.slnx`: يحتاج Testcontainers وDocker. الـdaemon متوقف.
- تطبيق migrations/RLS على PostgreSQL بدور `app` محدود.
- اختبارات ingestion التي تحتاج `aiosqlite` وpytest داخل بيئة هذا المشروع.
- استدعاء Ollama/مزود مدفوع، OCR لـPDF عربي ممسوح، ملفات كبيرة، timeout حي.
- Dense retrieval / groundedness / citations على النموذج الحالي.
- Browser E2E (تسجيل دخول، رفع، شات) بعد إصلاحات الواجهة.
- تحديث `educore-ai-service/.env` الفعلي إن كان ما زال على 5432/5672/6379 — لم تُقرأ الأسرار.

## قرارات منتج سُجّلت بدون انتظار

1. الجلسة تبقى JWT في localStorage حتى يوجد عقد كوكي HttpOnly متوافق مع Tauri.
2. حسابات السكرتيرة التجريبية تبقى Preview؛ إنشاء العضوية الحقيقية مسار الطلاب في RoleWorkspace.
3. لا تبديل embedding قبل خطة إعادة فهرسة واختبار رجوع.

## تشغيل محلي بعد تغيير المنافذ

مشروعان: جذر `.NET` على 5435، و`docker compose -p educore-ai up -d` داخل `educore-ai-service` على 5436/5673/6380. الواجهة Python على `127.0.0.1:8000`. العملاء الذين كانوا يستدعون `/api/users` بدون `X-Internal-API-Key` و`X-EduCore-Actor-Id` سيُرفضون عمدًا.

## متابعة تحقق حي إضافية

بعد ذلك أصبح Docker متاحًا. لتفادي لمس قواعد التطوير أو volumes الموجودة، شغّلت PostgreSQL مؤقتًا على `127.0.0.1:5545` باسم حاوية `educore-audit-pg-20261214`، ثم أوقفت الحاوية بعد الفحص. لم أوقف أو أعد تشغيل الخدمات القائمة.

| الفحص الإضافي | النتيجة |
|---|---|
| EF migrations على PostgreSQL مؤقت جديد | نجحت كل الـ11 migrations، حتى `20261213225403_StudentPortalAndAssignmentSubmissions`. |
| `db/roles.sql` ثم `db/rls.sql` | اكتمل التنفيذ بلا أخطاء. جرى التحقق من 43 جدولًا مفعّلًا عليه FORCE ROW LEVEL SECURITY، بينها جدول التسليمات. |
| مصدر .NET API عبر SDK 10.0.403 وعلى نفس قاعدة الاختبار | `/health/live` و`/health/ready` أعادا 200 Healthy. أوقفت حاويات الاختبار بعد ذلك. |
| Ollama محليًا | `/api/embed` أعاد HTTP 200 وembedding بطول 768 من `nomic-embed-text:latest`؛ `/api/generate` أعاد HTTP 200 والاستجابة المتوقعة `EDUCORE_AI_OK` من `qwen3-vl:2b-instruct-q4_K_M`. هذا يثبت أن الخادمين يعملان، لا جودة RAG أو تدريبًا مخصصًا. |

بقيت قيود مهمة: الـAPI لم يُختبر عبر رحلة دخول/رفع/شات في المتصفح، والواجهة لم تُختبر E2E؛ خدمة AI وقاعدة بياناتها/Redis/RabbitMQ لم تُشغّل كـstack متكامل؛ لم يُجرَ ingestion حي أو dense retrieval evaluation. Tesseract غير مثبت على المضيف، مع أن Dockerfile لخدمة AI يثبّت Tesseract وحزم الإنجليزية والعربية؛ لذلك لا يوجد إثبات لمعالجة PDF ممسوح OCR على هذا المضيف. لم أقرأ `.env` الفعلي ولم أغيّره. لا تزال قاعدة الجذر على المنفذ 5435 untouched، واختبار الـAPI المؤقت توقف بعد الفحص.

## جولة E2E حية (2026-12-14، موارد disposable فقط)

لا شهادة إطلاق. لم تُمس قاعدة `educore-postgres:5435` ولا `educore-api:8082` ولا volumes الإنتاج/التطوير. لم تُقرأ أسرار `.env`. لم يُستدعَ مزود مدفوع. لم يُخلط فضاء `nomic-embed-text` (768) مع `all-MiniLM-L6-v2` (384).

### ما نجح

| الفحص | الدليل |
|---|---|
| FastAPI `/api/health` | HTTP 200، `ai_provider=ollama`، النموذج `qwen3-vl:2b-instruct-q4_K_M` على المنفذ **18000** ثم **18001**. `/health` بدون `/api` يعيد 404. |
| S2S auth fail-closed | `GET /api/users` بلا مفتاح **401**. `POST /api/ai/chat` بلا مفتاح **401**، بمفتاح خاطئ **401**. |
| S2S chat حي | بمفتاح الاختبار الداخلي: **200** في ~0.38s؛ الإجابة `EDUCORE_S2S_OK` من Ollama. |
| MiniLM 384 | تحميل `all-MiniLM-L6-v2` من Hub بعد `HF_HUB_OFFLINE=0`؛ probe **384**. رفض خلط 768. |
| Ingestion نص اصطناعي + dense retrieve | رفع `photosynthesis.txt` → **201**. عمود المتجه `vector_dims=384`. Recall@1 للرمز `ZYTHOR-ALPHA-914` = **1.0**، درجة cosine ≈ **0.647**. |
| توليد مع grounding | `POST /api/ai/chat` أعاد **200** والنموذج المحلي؛ الرمز الفريد ظهر في الإجابة. هذا grounding عبر `sourceMaterial` + استرجاع داخل العملية، وليس إثبات جودة عربية عامة. |
| PDF نصي إنجليزي | طبقة نص: العلامة `OCR-EN-TEXT-221` وُجدت بدون OCR. |
| PDF ممسوح إنجليزي | داخل صورة `educore-e2e-ocr:20261214` (نفس حزم Dockerfile: `tesseract-ocr` + `eng` + `ara`): `used_ocr=true` والعلامة `OCR-EN-SCAN-441` وُجدت. Tesseract: `/usr/bin/tesseract`، tessdata `eng+ara`. |
| .NET disposable | Postgres `educore-e2e-net-pg-20261214:5547`. `dotnet-ef database update` طبّق حتى `20261213225403_StudentPortalAndAssignmentSubmissions`. `roles.sql`+`rls.sql` نجحا؛ عدّ RLS ≈ 41. API على **18082**: `/health/live` و`/health/ready` = **200**. |
| رحلة API | `POST /auth/welcome` ×2 = 200. `POST /auth/token` = 200. إنشاء مجموعة **201**. طالب **201**. رفع ملف `PUT /files/{id}/content` **200** والحالة `Uploaded`. `POST /ai/ask` **200** عبر S2S إلى 18001. |
| عزل المستأجر | مستأجر B: `GET /groups/{idA}` **404** `GROUP_NOT_FOUND`؛ قائمة مجموعات B فارغة؛ `GET /files?groupId=A` **404**؛ تنزيل ملف A بـB **404** `FILE_NOT_FOUND`. |
| متصفح مقابل API الاختباري | Vite على **5173** بـ`VITE_API_BASE_URL=http://127.0.0.1:18082/api/v1`. تسجيل الدخول بحساب welcome وصل `/app/home` (1 طالب، 1 مجموعة من الـAPI). بحث الطلاب: `زيثور` يُظهر الصف؛ `NOMATCH-XYZ` يعرض «مفيش طلاب.». صفحة المحتوى تعرض `note.txt` في الأرشيف. |
| timeout / أخطاء المزود | خادم محلي 18099 (تعليق 20ث) و18097 (502 JSON). `OpenRouterGenerator` مع `OLLAMA_TIMEOUT_SECONDS=2` → `APITimeoutError` بعد ≈2040ms. ضد 18097 → `InternalServerError` «Error code: 502». `dotnet test …HttpAiProviderTests`: **3 passed** (نجاح الحمولة + تعيين 502 دون تسريب حقول إضافية). |
| اختبارات/بناء محدودة | pytest `test_public_api_auth.py` + `test_s2s_exam_contract.py`: **14 passed**. `npm run build`: نجح (65 modules). |

### ما فشل أو لم يُثبت (ليس PASS)

| البند | النتيجة |
|---|---|
| مسار `/api/chat/sessions/{id}/ask` | إنشاء الجلسة **201** ثم السؤال **403** `Cannot access this chat session.` الاسترجاع الكثيف نجح SQLًا؛ مسار SSE للجلسة لم يُغلق. لم يُعدَّل كود الجلسة في هذه الجولة. |
| PDF عربي نصي | طبقة النص خرجت بترميز معطوب (`OCR-AR-TEXT-330` غير موجودة كيونيكود سليم). عيب تثبيت النص في الـfixture/الخط، لا نتيجة OCR. |
| PDF عربي ممسوح | OCR داخل الصورة **اشتغل** (`used_ocr=true`) لكن النص `HUU-OU-O0UU-552` ولم يُلتقط `OCR-AR-SCAN-552`. `tesseract -l ara` على PNG أعطى تخمينًا فاسدًا كذلك. **فشل جودة OCR العربي على هذه العينة**؛ الحزم `ara` موجودة. لم يُثبَّت Tesseract على المضيف. |
| صورة خدمة AI الكاملة | لم تُبنَ `educore-ai-service/Dockerfile` حتى النهاية (pip+MiniLM ثقيل). أُصلحت نسخة `COPY educore` الناقصة قبل `pip install -e`. الاختبار استُخدم بصورة disposable بنفس أوامر `apt` الخاصة بـTesseract. |
| Redis/RabbitMQ | لم يُنشآ. FastAPI عمل بدون وسيط؛ معالجة المستند كانت `task_always_eager` / `process_document_task.run` داخل العملية. رفع HTTP ما زال يعيد `task_id` لـCelery. لا إثبات لعامل خلفي حي. |
| رفع الملف من مربع المتصفح | أدوات المتصفح لا تدعم اختيار ملف نظامي. الرفع أُثبت عبر API ثم ظهور `note.txt` في الأرشيف بعد تسجيل الدخول. |
| Timeout عبر مسار .NET الحي | لم يُعد تشغيل API 18082 على خادم التعليق. الإثبات الحتمي كان على مولد Python و`HttpAiProviderTests`. |
| مجموعة .NET الكاملة 209 | لم تُعد. شُغّل فلتر `HttpAiProviderTests` فقط. |

### أوامر مختصرة

```
# FastAPI اختباري (18001) + pgvector 5546 — ليس 5435/5436 التطوير
curl -sS http://127.0.0.1:18001/api/health
# MiniLM ingest/retrieve: Recall@1=1.0، dims=384
# OCR image: docker run educore-e2e-ocr:20261214 …
# API: http://127.0.0.1:18082  (Platform__ConnectionString → 5547)
# Vite: VITE_API_BASE_URL=http://127.0.0.1:18082/api/v1 npm run dev -- --port 5173
dotnet test tests/EduCore.Infrastructure.Tests/EduCore.Infrastructure.Tests.csproj -c Release --filter FullyQualifiedName~HttpAiProviderTests
PYTHONPATH=educore-ai-service python -m pytest educore-ai-service/tests/test_public_api_auth.py educore-ai-service/tests/test_s2s_exam_contract.py -q
cd web && npm run build
```

موارد هذه الجولة تُنظَّف بعد التقرير (`educore-e2e-*`، 18001/18082/5173 الاختبارية). الحاويات `educore-postgres` / `educore-api` / `educore-s3mock` بقيت تعمل.
