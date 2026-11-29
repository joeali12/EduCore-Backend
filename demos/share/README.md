# demos/share — نقطة الانتجريشن (Frontend + Database → Backend)

هذا المجلد هو **نقطة الدخول** لتيم الواجهة وتيم الداتابيس على فرع `demo/1-layered-api`.
الريبو هنا باك إند (+ شغل الـ AI مدمج جوّه الـ API). مفيش harness فرونت قديم.

## المحتويات

| ملف | لمن | الغرض |
| --- | --- | --- |
| `EduCore-UI-Demo.html` | الكل | معاينة بوابات المنتج (بروتوتايب تفاعلي) |
| `EduCore-UI-Demo-source.zip` | تيم الفرونت | مصدر الديمو للتعديل والمراجعة |
| `SHARE-WITH-TEAM.md` | تيم الفرونت | حسابات التجربة وطريقة العرض |
| `HANDOFF-DATABASE.md` | تيم الداتابيس | فجوات الأدوار/العزل المطلوبة للربط بالـ DB |

## تيم الواجهة (فرونت جديد)

1. راجع الفلووز من `EduCore-UI-Demo.html` واقرأ `SHARE-WITH-TEAM.md`.
2. ابنِ العميل الجديد ضد العقود الحقيقية — **مش** ضد localStorage الديمو:
   - عقود: `src/EduCore.Contracts`
   - مسارات الـ API: `src/EduCore.Api/Features/`
   - OpenAPI (Development): `http://localhost:8082/openapi/v1.json`
   - Auth (cookie BFF أو JWT): انظر `DEMO-1.md` في جذر الريبو  
     (`POST /api/v1/auth/token`, `POST /api/v1/auth/refresh`, cookie `educore.sid` + CSRF)
3. شغّل الباك إند محليًا (من جذر الريبو):

```bash
docker compose up -d postgres s3mock
docker compose --profile setup run --rm migrate
docker compose --profile setup run --rm --no-deps configure-db
docker compose up --build -d
curl --fail http://localhost:8082/health/ready
```

## تيم الداتابيس

1. اقرأ `HANDOFF-DATABASE.md` (Role = Teacher، `group.teacher_id`، عزل داخل السنتر، …).
2. طبّق التعديلات عبر:
   - EF migrations: `src/EduCore.Infrastructure/Persistence/Migrations`
   - RLS / roles: `db/rls.sql`, `db/roles.sql`
3. بعد المigrations، الانتجريشن مع الـ API يكون على نفس `Features/` والخدمات في Infrastructure — نفس الفرع.

## تيم الـ AI (مدمج مع الباك إند)

شغل الـ AI موجود جوّه الباك إند (مثلًا `AiService`, `HttpAiProvider`, `OpenAiProvider`، واختبارات/seeds مرتبطة).
الإعداد المحلي: `AiService__*` و `Providers__*` في `.env.example` / `DEMO-1.md`. لا تحتاج مجلد فرونت منفصل للانتجريشن.

## خريطة سريعة

```text
demos/share/     ← ابدأ هنا (مراجعة + handoff)
src/             ← مصدر الحقيقة للـ API + AI
db/              ← RLS + seeds DEMO-1
DEMO-1.md        ← auth / JWT / smoke notes
```
