# EduCore — مراجعة شاملة للمكدس

**التاريخ:** 2026-12-14  
**النطاق:** قاعدة البيانات، .NET API/worker، خدمة Python AI، RAG والنماذج، React/Vite، إعدادات Compose والاختبارات.  
**النتيجة:** **غير جاهز لإطلاق عام** قبل إغلاق عيوب الواجهة والأمان وتحديث الحزم، ثم إعادة التحقق على بيئة فيها PostgreSQL وDocker.

## ملخص تنفيذي

المشروع يحتوي على أساس هندسي جيد في الـBackend: .NET 10، PostgreSQL وEF migrations، تقسيم صلاحيات قاعدة البيانات، سياسات RLS، اختبارات تكامل، وواجهة Python مستقلة للـAI مع pgvector وCelery. لكن المشروع ليس مسارًا واحدًا قابلًا للتشغيل والاختبار من Compose واحد؛ خدمة الـAI تحتفظ بقاعدة PostgreSQL ثانية، والـCompose الخاص بها يتعارض مع اسم حاوية ومنفذ قاعدة البيانات الرئيسية.

الذكاء الاصطناعي **يستخدم نماذج مدربة مسبقًا ولا يظهر في المستودع تدريب أو fine-tuning على بيانات EduCore**. التخصيص يحصل عبر RAG على ملفات المقرر. الأدلة الحالية لا تكفي لإثبات دقة RAG العربية أو ملاءمة النموذج؛ تقرير تقييم AI الموجود قديم ويستخدم إعدادات/نماذج مختلفة عن القيم الافتراضية الحالية.

## النتائج ذات الأولوية

| الأولوية | الملاحظة | الدليل والحالة |
|---|---|---|
| **P0 قبل أي إتاحة عامة** | واجهات FastAPI العادية لا تطلب هوية مصادقًا عليها. الـS2S endpoint وبعض ingestion محميان بمفتاح داخلي، لكن `/api/users` وغيرها من الراوتر العام لا تظهر عليها حماية router-level. مثال مباشر: `GET /api/users` يعيد الاسم والبريد والدور. | `educore-ai-service/educore/main.py:57-60` يركب الراوترات كما هي؛ `educore-ai-service/educore/api/routes.py:168-213`. وثائق AI نفسها تصف الخدمة كعرض محلي وتقول إنها لا تربط الطلب بمستخدم موثق. هذا مقبول فقط خلف loopback/شبكة داخلية موثوقة؛ ليس آمنًا كواجهة عامة متعددة المستأجرين. |
| **P1** | واجهة React لا تجتاز build المشروع بسبب TypeScript، رغم نجاح Vite عند تشغيل bundler وحده. | `npm run build` يفشل: `RoleWorkspacePage.tsx:53` يعرّف `setSearch` لكنه لا يستخدمه. `npx vite build` ينجح؛ هذا لا يعوض فشل `tsc -b`. |
| **P1** | اعتمادان .NET ظهرا في فحص NuGet كضعيفين أمنيًا: `Microsoft.Bcl.Memory 9.0.0` (High) و`System.Formats.Cbor 9.0.0` (Moderate). | `dotnet restore EduCore.slnx` و`dotnet list EduCore.slnx package --vulnerable --include-transitive`. الأول عابر لمشاريع API/Infrastructure/Worker/Tests، والثاني ظهر للـWorker. تقرير الفحص ربطهما بـGHSA-73j8-2gch-69rq وGHSA-vmv3-wvjp-wqpj. |
| **P1** | بيانات الدخول في الواجهة تحفظ access وrefresh tokens في `localStorage`، ما يجعل سرقة الجلسة ممكنة عند وجود XSS في أصل الواجهة. | `web/src/services/token-store.ts:1-14` و`api-client.ts:121-129`. الـBackend لديه مسار cookie/CSRF حسب README؛ الأفضل أن تستخدم الواجهة الجلسة HttpOnly حيثما أمكن، أو توثق وتختبر المخاطر وضوابط CSP/XSS إذا كان JWT في التخزين المحلي قرارًا مقصودًا. |
| **P1** | مسار إدارة حساب الطالب/السكرتير في الواجهة محلي للمتصفح فقط، وليس إنشاء حساب حقيقي في الـBackend. | `web/src/pages/ManagedAccountsPage.tsx:17-24,48` يستخدم `preview-accounts.ts` و`localStorage`، والصفحة نفسها تنص على أن الربط يحتاج endpoint. أسماء المجموعات كذلك تأتي من بيانات demo. لا تعرض هذا التدفق كإدارة حسابات إنتاجية. |
| **P1** | إعداد النموذج الافتراضي للتضمين غير متسق مع احتياج المنتج العربي، كما أنه لا يطابق تقرير التقييم. | `educore-ai-service/educore/config.py` يضبط `all-MiniLM-L6-v2` و384 بُعدًا، بينما `EVALUATION_REPORT.md` يوثق اختبار `paraphrase-multilingual-MiniLM-L12-v2`. بطاقة النموذج الأول تصفه كنموذج sentence similarity عام ولا تدعي تعدد اللغات؛ توجد نسخة متعددة اللغات مناسبة للتقييم كبديل. يلزم مجموعة استعلامات عربية/إنجليزية وقياس Recall@k/MRR قبل تغيير الافتراضي. تبديل نموذج التضمين يتطلب إعادة تضمين كل المقاطع حتى لو بقيت الأبعاد 384. [بطاقة all-MiniLM-L6-v2](https://huggingface.co/sentence-transformers/all-MiniLM-L6-v2) و[بطاقة multilingual MiniLM](https://huggingface.co/sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2). |
| **P1** | تشغيل Compose للـAI بالتوازي مع الـCompose الرئيسي يتصادم: كلاهما يطلب `container_name: educore-postgres`، والـAI ينشر 5432 بينما الرئيسي يستخدم 5435. | `docker-compose.yml:4-13` و`educore-ai-service/docker-compose.yml:11-20`. أضف أسماء حاويات/شبكات/منافذ فريدة أو Compose موحدًا؛ وقرر إن كانت قواعد البيانات منفصلة عن قصد وكيف تتم مزامنة مرجع المستخدم/المقرر/الملف. |
| **P2** | لا يوجد دليل حديث كافٍ على جودة النموذج أو grounding. | `docs/EVALUATION_REPORT.md` مؤرخ 2026-11-21: 24/24 في تشغيل قديم، يستخدم Groq/Gemini وتضمين multilingual، بينما الإعداد الحالي في `config.py` محلي Ollama و`all-MiniLM-L6-v2`. لا توجد نتيجة حديثة على إعداد ديسمبر، ولا benchmark ثابت للتذكر/الاستشهاد/الهلوسة/اللغة أو زمن الاستجابة. |
| **P2** | نموذج المقاطع والاسترجاع بسيط ويحتاج اختبار جودة وتحمّل. | `config.py`: مقطع 500 حرف، تداخل 100، أعلى 3 نتائج وحد أدنى 0.3؛ `retriever.py` يستخدم dense cosine فقط، و`repositories.py:207-236` يرشح بمشروع/مستند وحالة الفهرسة. أضف مجموعة تقييم وتحقق من ملفات PDF العربية وOCR، واسترجاع هجين/إعادة ترتيب فقط إذا أثبت القياس تحسنها. |
| **P2** | التحقق الكامل من الـDB والتدفقات لم يتم في هذه البيئة. | Compose وTestcontainers لم يستطيعا الاتصال بـDocker. بالتالي لم تُطبق migrations على PostgreSQL فعلي ولم تُختبر RLS/الأدوار/الاسترجاع والـworker end-to-end هنا. |

## قاعدة البيانات والـBackend

- الـBackend الرئيسي يستخدم PostgreSQL 17 وEF Core migrations، ويحتفظ بـRLS والأدوار في `db/rls.sql` و`db/roles.sql`. فصل صلاحيات الـruntime عن المهاجر جيد تصميميًا. توجد أيضًا قاعدة مستقلة لخدمة AI (PostgreSQL 16 + pgvector) ومخطط Alembic خاص بها؛ لا توجد قاعدة واحدة مشتركة بين الخدمتين.
- استعلام استرجاع AI يحدد `project_id`، ويشترط أن يكون المستند مفهرسًا، ويدعم قصر البحث على `document_id`. هذه حماية مفيدة على مستوى التطبيق، لكنها لا تعوض مصادقة المستخدم أو عزل قاعدة البيانات نفسها إذا وصل عميل مباشر للـPython API.
- المفتاح الداخلي بين .NET وAI يستخدم مقارنة ثابتة الزمن ويفشل مغلقًا إذا لم يُضبط، حسب `educore-ai-service/educore/api/internal_auth.py`. يجب حماية **كل** واجهات الاستخدام العادية بهوية موثقة وصلاحية مشتقة من الجلسة، لا بمعرّفات `user_id`/`project_id` يرسلها العميل.
- لا أستنتج سلامة migrations أو سياسات RLS من قراءة SQL وحدها؛ يلزم تطبيقها وفحصها على PostgreSQL فعلي، مع اختبارات cross-tenant سلبية.

## الذكاء الاصطناعي والتدريب

- مسار الاستخدام هو نموذج محادثة جاهز + نموذج embeddings جاهز + ملفات مقررات مفهرسة في pgvector. هذا **RAG** وليس تدريبًا للنموذج على بيانات المؤسسة.
- لم أجد بيانات تدريب منظمة، كود fine-tuning، سجل تجارب/إصدارات نموذج مخصص، أو تقييمًا مقارنًا يثبت أن نموذجًا “اتدرب صح”. النموذج المحلي Qwen3-VL المذكور في وثائق AI موجود كخيار inference؛ وجوده لا يعني أنه تدرب على بيانات EduCore.
- لتقييمه بشكل صحيح: أنشئ corpus تجريبيًا منزوع البيانات الشخصية، وأسئلة عربية فصحى/عامية وإنجليزية مع إجابة مرجعية ومقاطع مصدر صحيحة؛ قس retrieval Recall@k/MRR، دقة الإجابة، نسبة الادعاءات غير المدعومة، وصحة citations. افصل تقييم RAG عن تقييم توليد الامتحانات والتصحيح.
- قبل تفعيل مزود خارجي، تحقق من موافقة نقل محتوى الطلاب/المذكرات وسياسة الاحتفاظ، ولا تضع الأسرار في frontend أو سجلات. لم أقرأ محتوى `.env` ولم أرسل طلبات إلى مزود AI مدفوع.

## الواجهة

- إعداد `.env.example` يجعل وضع المصادقة الافتراضي `api`، ويوجد عميل API مع refresh وCSRF. مع ذلك، وجود صفحات `preview-accounts.ts` و`demo.ts` يعني أن بعض المسارات تجريبية؛ لازم يتحدد ويظهر بوضوح أيها live وأيها preview.
- خطأ TypeScript الحالي يمنع أمر CI المعتاد `npm run build` من النجاح. لا أعتبر نجاح Vite وحده release build ناجحًا.
- لم أجرِ browser E2E بسبب عدم وجود API/قاعدة بيانات عاملة. لم تُختبر رحلة تسجيل الدخول، إضافة طالب، رفع ملف، توليد امتحان، التحصيل، والتنقل حسب الأدوار من المتصفح.

## الاختبارات المنفذة والنتيجة

| التحقق | النتيجة |
|---|---|
| Python `compileall -q educore` | ناجح (فحص syntax فقط، وليس اختبارات سلوكية). |
| `npm run build` | فشل بسبب `TS6133` في `RoleWorkspacePage.tsx:53`. |
| `npx vite build` | ناجح؛ bundle الإنتاج تكوّن. |
| `.NET 10.0.403 dotnet test EduCore.slnx -c Release --no-restore` | جُمعت المشاريع؛ 58 ناجح، 147 فشلوا عند تهيئة Testcontainers لعدم اتصال Docker، 205 إجماليًا. هذه ليست 147 إخفاقات منطق تطبيق مؤكدة. ظهر أيضًا تحذير C# لمعامل `sequences` غير المستخدم في `StudentService.cs`. |
| NuGet vulnerability audit | ظهر High لـ`Microsoft.Bcl.Memory 9.0.0` وModerate لـ`System.Formats.Cbor 9.0.0`. |
| Python pytest / AI model live smoke | لم يُنفذ. محاولة `uv run --extra dev pytest` اختارت Python 3.14 وحاولت تنزيل PyTorch/CUDA بحجم كبير؛ أوقفتها قبل التثبيت أو تشغيل الاختبارات. لم تُستخدم مفاتيح `.env` ولم تُرسل استدعاءات خارجية. |
| قاعدة البيانات، Docker Compose، المتصفح | تعذر end-to-end لغياب Docker/خدمات DB وAPI. |

## بوابة الإطلاق المقترحة

1. إغلاق كل واجهات Python العامة بهوية وصلاحيات حقيقية، مع اختبارات IDOR وعزل مستأجرين؛ أو إبقاؤها loopback-only وإيقاف نشرها تمامًا.
2. إصلاح TypeScript، ثم `npm run build` كامل.
3. تحديث الحزم الضعيفة وإعادة فحص NuGet.
4. تشغيل stack متكامل بأسماء/منافذ DB غير متعارضة، تطبيق migrations والأدوار وRLS على DB نظيفة، واختبار tenant isolation والنسخ/الاستعادة.
5. توحيد نموذج التضمين المستخدم في التطوير والتقييم، وإنشاء benchmark عربي/إنجليزي قابل لإعادة التشغيل وإعادة الفهرسة عند اعتماد نموذج جديد.
6. استبدال مسارات الحسابات/المجموعات التجريبية بواجهات Backend أو عزلها بعلامة Preview واضحة لا يمكن تفعيلها في build الإنتاج.
7. تشغيل اختبارات .NET وAI كاملة وbrowser E2E في CI مع خدماتها، ثم نشر تقرير النتائج بدل اعتبار تعذر الخدمة نجاحًا.

## حدود المراجعة

الشجرة تحتوي تغييرات محلية كثيرة قبل بدء المراجعة؛ لم أعدلها ولم أرجعها. أنشأت هذا التقرير والبرومبت فقط. فحصت الكود والاختبارات التي أمكن تشغيلها، لكن لغياب Docker والمزودات لم أتمكن من إثبات تشغيل DB/worker/AI الحقيقي أو رحلة المتصفح كاملة. لذلك هذا تقرير مراجعة واسع بالأدلة المتاحة، وليس شهادة جاهزية إنتاج.

## إعادة التحقق بعد الإصلاحات — 2026-12-14

انظر أيضًا تقرير المتابعة: [`2026-12-14-audit-follow-up.md`](2026-12-14-audit-follow-up.md). أُعيدت الفحوصات التالية على الشجرة بعد الإصلاحات:

| الفحص | النتيجة |
|---|---|
| `npm run build` | ناجح: `tsc -b && vite build`. |
| `dotnet build src/EduCore.Infrastructure/EduCore.Infrastructure.csproj -c Release --no-restore` | ناجح: 0 تحذيرات، 0 أخطاء. |
| `dotnet list EduCore.slnx package --vulnerable --include-transitive` | لا حزم ضعيفة ظاهرة في أي مشروع. |
| اختبارات Python للمصادقة وS2S | 14 ناجحًا، مع 4 تحذيرات deprecation من FastAPI/pytest-asyncio. |
| اختبارات Python لتوليد التقييم وgrounding | 25 ناجحًا + 14 subtests. |
| اختبار HTTP محلي لخدمة FastAPI على loopback | `/api/health` أعاد 200؛ طلب مستخدم بلا مفتاح أعاد 401؛ تعداد المستخدمين وملف مستخدم آخر أعادا 403. استخدمت مفتاحًا اختباريًا ومخزن ملفات مؤقتًا، دون قاعدة بيانات أو مزود AI. |
| `docker compose config --quiet` للـCompose الرئيسي وخدمة AI | كلا الملفين صالحان نحويًا؛ لم تُشغّل الحاويات. |
| `scripts/eval_rag.py` | Recall@k وMRR = 1.0 على 3 أسئلة قابلة للإجابة، بطريقة lexical فقط، دون استدعاء النموذج؛ ليست نتيجة جودة dense RAG. |

حاولت جمع `test_teacher_model_fixes.py` لكنه لم يصل للتنفيذ لغياب Streamlit في بيئة Python المتاحة. `aiosqlite` غير مثبت، لذلك اختبارات ingestion التي تعتمد عليه لم تُشغّل. اختبارات .NET الكاملة ما زالت محجوبة عن التحقق: المحاولة السابقة جمعت المشاريع، ونجح 58 اختبارًا، بينما فشل 147 عند بدء Testcontainers لعدم اتصال Docker. لا تُحتسب هذه الإخفاقات نجاحًا أو عيوبًا مؤكدة في منطق المنتج.

ملاحظة مسار عام: `/api/ai/status` ما زال مستثنى من `require_actor` مع `/api/health`، ويرجع اسم المزود والنموذج وقائمة النماذج المحلية. هذا لا يكشف المفتاح، لكنه يكشف معلومات تشغيلية؛ أغلقه أو قلّص استجابته إذا كانت الخدمة ستتاح خارج loopback. مسارات S2S `/api/ai/*` منفصلة ومحمية بالمفتاح الداخلي.

### تشغيل Docker واختبارات EF بعد ذلك

أصبح Docker متاحًا أثناء إعادة التحقق، ووجدت حاويات .NET/PostgreSQL/S3mock/worker المحلية تعمل. أُعيد تشغيل `dotnet test EduCore.slnx -c Release --no-restore`؛ النتيجة بقيت **58 ناجحًا و147 فاشلًا من 205**، لكن السبب الآن محدد: كل اختبارات PostgreSQL تفشل في تهيئة الـfixture مع `PendingModelChangesWarning` قبل تنفيذ assertions. فحص `dotnet-ef migrations has-pending-model-changes` أكد أن نموذج `EduCoreDbContext` تغيّر منذ آخر migration.

التغييرات المرئية التي تحتاج migration تشمل أعمدة جديدة في `academic.students` (`UserId`, `Phone`, `QrPayload`, `ActivationTokenHash`, `ActivationExpiresAt`)، زيادة طول `StudentCode`، أعمدة `learning.file_objects.extracted_text`، كيان/جدول `academic.assignment_submissions` وفهرسه الفريد، وقيود alternate/composite key. لا تُعامل الاختبارات الـ147 كأخطاء منطق مؤكدة؛ لم تبدأ لأن الـfixture رفض النموذج غير المهاجر.

هذا هو مانع التحقق الأول الآن: يجب إضافة migration ومراجعة مساري `Up`/`Down` ومطابقة `db/rls.sql` قبل اعتبار تغطية tenant isolation مختبرة. `db/rls.sql` يحتوي سياسات للجدول الجديد، لكن لا migration ينشئ الجدول حاليًا.

كما أعاد `GET /health/ready` على API الموجود محليًا 503. فحص قراءة فقط لقاعدة `educore` وجد **صفر migration IDs مطبقة** في `platform.__ef_migrations_history` وصفر جداول tenant ذات RLS مفقود (لا يثبت وجود مخطط التطبيق أصلًا). لذلك الخدمة الحالية ليست readiness-ready، ولا يوجد تحقق حي لـRLS. لم أطبق migrations على قاعدة البيانات المحلية ولم أضف migration في هذه الجولة.

### تحقق بعد إضافة migration — 2026-12-14

بعد إضافة `20261213225403_StudentPortalAndAssignmentSubmissions` وتقريرها [`2026-12-14-student-portal-migration.md`](2026-12-14-student-portal-migration.md)، أعدت التحقق مستقلًا:

| الفحص | النتيجة |
|---|---|
| `dotnet-ef migrations has-pending-model-changes` | ناجح: لا تغييرات معلّقة. تحذير الأدوات: CLI المحلي 10.0.3 أقدم من EF runtime 10.0.14، لكنه أكمل الفحص. |
| `dotnet build EduCore.slnx -c Release --no-restore` | ناجح: 0 تحذيرات، 0 أخطاء. |
| `dotnet test EduCore.slnx -c Release --no-build --no-restore` | ناجح على Testcontainers: 209/209، لا فشل ولا تخطي. يشمل اختبار المخطط/RLS واختبار دورة migration. |
| اختبار `StudentPortalMigrationLifecycleTests` منفردًا | ناجح: 1/1 على حاوية خاصة. |
| `npm run build` | ناجح: `tsc -b && vite build`. |
| اختبارات AI/Python المتاحة | 39 ناجحًا، 14 subtests، و4 تحذيرات deprecation. |
| NuGet vulnerability audit | لا حزم ضعيفة في المشاريع السبعة. |

لم تُطبق الهجرة على قاعدة التطوير المحلية؛ فحص القراءة بعد الاختبارات وجد سجلها ما زال عند صفر migrations مطبقة، كما أن حاويات Testcontainers اختفت بعد الاختبار. لذلك `/health/ready` المحلي يظل 503 حتى تشغيل مسار التهيئة المحلي الموثق، وهذا منفصل عن نجاح التحقق على قواعد disposable. ما زال OCR العربي، اختبار متصفح E2E، Dense RAG/Ollama حي، ومزودي الخارج غير مختبرين. لا تُعلن إطلاقًا اعتمادًا على هذه الجولة وحدها.
