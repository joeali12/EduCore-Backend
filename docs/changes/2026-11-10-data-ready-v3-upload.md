# ملخص إضافات نسخة data-ready-v3

**الـ commit:** `becdfda` — Add data-ready v3 snapshot: load-test tooling and local ops updates
**مقارنة بـ:** `7d8eb7b` (Improve database team onboarding documentation)
**التاريخ:** 2026-11-10
**الفرع:** `main`

الـ commit ده مبني فوق تاريخ الريبو الموجود، والفرق الفعلي عن الـ commit اللي قبله **11 ملف**:
3 ملفات جديدة، و8 ملفات معدّلة (منهم 2 التغيير فيهم شكلي فقط — نهايات الأسطر).

---

## 1) أداة اختبار الأحمال — `tools/performance/EduCore.LoadTest/` (جديد)

مشروع console جديد على `.NET 10` بيقيس أداء الـ API تحت حمل حقيقي، بدل ما الاختبار يبقى
أرقام نظرية. بيتعامل مع الـ BFF session cookies والـ CSRF زي أي عميل حقيقي.

| الملف | الوظيفة |
| --- | --- |
| `EduCore.LoadTest.csproj` | مشروع `Exe` على `net10.0` مع `ImplicitUsings` و`Nullable` |
| `Program.cs` | محرك الاختبار الكامل (230 سطر) |

**تفاصيل `Program.cs`:**

- **مصادقة حقيقية:** `POST /api/v1/auth/login` بكوكيز، بعدها بيقرأ كوكي الـ CSRF (أو يطلبه من
  `/api/v1/auth/csrf`) ويستخدمه في هيدر `X-CSRF-Token` لكل طلب كتابة.
- **توزيع الحمل:** 80% قراءة / 20% كتابة (`index % 5 == 4` هو طلب الكتابة).
- **مسارات القراءة:** `/api/v1/students/?limit=50`، `/api/v1/groups/?limit=50`،
  `/api/v1/reports/dashboard`، `/api/v1/reports/payments`.
- **مسار الكتابة:** `POST /api/v1/attendance/` ببيانات حضور لطالب من الـ dataset الصناعي.
- **ضبط معدل الإرسال:** جدولة دقيقة حسب `Rps` والوقت المنقضي، مع سقف `Concurrency`، وتسجيل
  عدد الطلبات اللي اتلغت بسبب السقف (`droppedForConcurrency`) وأقصى تزامن فعلي
  (`maxObservedConcurrency`).
- **معرّفات صناعية حتمية:** `SyntheticIds` بتولّد UUIDs من `MD5` على نمط ثابت
  (45000 طالب / 50 طالب لكل مجموعة / 4 حصص)، فبتطابق الـ seed بدل ما تعمل بيانات عشوائية.
- **القياسات:** p50 / p95 / p99، الـ RPS الفعلي، نسبة أخطاء HTTP، نسبة الأخطاء التقنية
  (5xx أو فشل اتصال)، وتوزيع أكواد الحالة.
- **المخرجات:** تقرير JSON + عيّنة لكل طلب في CSV داخل `artifacts/performance/`
  باسم `load-test-yyyyMMdd-HHmmss.*`.
- **إعدادات افتراضية:** `--base-url http://localhost:8082`، `--rps 200`، `--seconds 1800`
  (30 دقيقة)، `--concurrency 500`، `--email load-owner-a@example.invalid`،
  و`--output artifacts/performance`. الباسورد من `EDUCORE_LOADTEST_PASSWORD`.

## 2) سكربت seed لـ Windows — `tools/performance/seed-local.ps1` (جديد)

نسخة PowerShell مكافئة لـ `seed-local.sh` الموجود، عشان الفريق يشتغل على ويندوز من غير Bash.
نفس حواجز الأمان:

- مش بيشتغل غير بفلاج صريح `-ApplyLocalSyntheticData`.
- بيتأكد إن الكونتينر `educore-postgres` شغّال على `postgres:17-alpine`.
- بيتأكد إن الاتصال فعلاً `educore:local-socket:postgres` (قاعدة محلية عبر Unix socket فقط).
- بيطلب كتابة العبارة الحرفية `SEED LOCAL EDUCORE` قبل أي كتابة.
- بينفّذ `tools/performance/seed-local.sql` بـ `ON_ERROR_STOP=1` داخل transaction.
- بيحاول يلاقي `docker.exe` في `PATH` وبعدين في مسارات Docker Desktop المعتادة.

## 3) `docker-compose.yml` (معدّل)

- **بورت PostgreSQL قابل للضبط:** بقى `127.0.0.1:${EDUCORE_POSTGRES_HOST_PORT:-5435}:5432`
  بدل `5434` ثابت، فتقدر تفادي تعارض البورتات من غير ما تعدّل الملف. الكونتينرات لسه
  بتتكلم مع `postgres:5432` جوّه الشبكة.
- **خدمة `loadtest` جديدة** تحت profile اسمه `performance`: بتشغّل مشروع الاختبار من
  `mcr.microsoft.com/dotnet/sdk:10.0.403` على نفس شبكة الـ API (`--base-url http://api:8080`)،
  فالـ API بيشوف عميل داخلي مباشر والكوكيز بتفضل شغالة.
- **رفع حد المعدل محلياً فقط:** `RateLimit__GlobalPermitLimit=30000` و
  `GlobalWindowSeconds=60` على خدمة الـ API، عشان الاختبار يقيس الـ API مش الـ rate limiter
  الإنتاجي. ده محلي فقط والـ API منشور على loopback.

## 4) التوثيق (معدّل)

| الملف | التعديل |
| --- | --- |
| `docs/operations/local-docker.md` | شرح بورت `5435` و`EDUCORE_POSTGRES_HOST_PORT`، وتعليمات تشغيل الـ seed بالـ Bash والـ PowerShell، وحدود البيانات الصناعية |
| `docs/operations/local-synthetic-load-data.md` | إضافة مسار Windows PowerShell، وشروط ما قبل التشغيل (اعتماد data dictionary ثم خطوات schema/RLS)، والتأكيد إن الـ seed منفصل عن قاعدة `edu_core 2` وعن Excel import |
| `docs/data-dictionary-draft.md` | صياغة حالة الـ migration: موجودة في الريبو لكنها **لم تُطبَّق على أي قاعدة بيانات** |
| `docs/operations/database-provisioning.md` | نفس الصياغة: `Procedure ready; not executed against any database` |

## 5) `README.md` (معدّل — إزالة قسم)

الـ commit شال من الـ README قسم **"Database team: start here"** بكل أقسامه الفرعية
(`Start an isolated local database` و`Schema-change workflow`) — 92 سطر محذوف مقابل 16 مضاف،
وغيّر وصف الـ compose من `s3mock` إلى `MinIO`.

> **تنبيه:** القسم ده كان اتضاف في الـ commit اللي قبله (`7d8eb7b`). لو مطلوب يفضل على `main`،
> رجّعه بـ `git show 7d8eb7b:README.md > README.md` أو اعمل revert للجزء ده بس.

## 6) تغييرات شكلية فقط

`src/EduCore.Api/Properties/launchSettings.json` و
`workers/EduCore.Worker/Properties/launchSettings.json` — الفرق نهايات أسطر (CRLF/LF) بس،
مفيش أي تغيير في المحتوى أو السلوك.

---

## إزاي تشغّل اختبار الحمل محلياً

```bash
# 1) شغّل قاعدة البيانات وطبّق الـ migrations والـ roles/RLS
docker compose up -d postgres
docker compose --profile setup run --rm migrate
docker compose --profile setup run --rm --no-deps configure-db

# 2) ولّد البيانات الصناعية (مرة واحدة)
./tools/performance/seed-local.sh --apply-local-synthetic-data
# أو على ويندوز:
.\tools\performance\seed-local.ps1 -ApplyLocalSyntheticData

# 3) شغّل الـ API والـ worker
docker compose up --build -d

# 4) شغّل الاختبار على نفس شبكة الـ compose
docker compose --profile performance run --rm loadtest
```

أو من غير Docker للاختبار نفسه:

```bash
dotnet run --project tools/performance/EduCore.LoadTest -- --base-url http://localhost:8082 --rps 200 --seconds 300
```

## قيود وملاحظات

- الأداة والـ seed **محليين فقط**؛ مش بيلمسوا أي provider حقيقي (لا دفع، لا رسائل، لا AI).
- البيانات الصناعية بإيميلات `.invalid` وباسورد محلي معروف، والـ SQL بيرفض التشغيل التاني
  قبل ما تعمل reset للقاعدة.
- ده **مش** دليل على اجتياز بوابة الأداء (200 RPS)؛ لسه مطلوب تشغيل موثّق في بيئة الهدف.
- ملفات الـ seed (`seed-local.sql`) و`seed-local.sh` كانوا موجودين قبل الـ commit ده؛
  الإضافة هنا هي نسخة PowerShell + أداة الاختبار + ربط الـ compose والتوثيق.
