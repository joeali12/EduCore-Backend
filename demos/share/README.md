# demos/share — نقطة الانتجريشن (Frontend + Database → Backend)

نقطة الدخول لتيم الواجهة وتيم الداتابيس على فرع `demo/1-layered-api`.
الريبو هنا باك إند (+ AI مدمج في الـ API). مفيش harness فرونت قديم.

## المحتويات

| ملف | لمن | الغرض |
| --- | --- | --- |
| `EduCore-UI-Demo.html` | الكل | معاينة بوابات المنتج (بروتوتايب تفاعلي) |
| `EduCore-UI-Demo-source.zip` | تيم الفرونت | مصدر الديمو (`index.html` + `app.js` + `store.js` + `styles.css`) |
| `HANDOFF-DATABASE.md` | تيم الداتابيس | فجوات الأدوار/العزل للربط بالـ DB |
| `README.md` (هذا الملف) | الكل | عرض الديمو + خريطة الانتجريشن |

## عرض الديمو

1. افتح `EduCore-UI-Demo.html` في Chrome من هذا المجلد.
2. لو المتصفح منع `file://`، من جذر الريبو:
   ```bash
   python3 -m http.server 5174 --bind 127.0.0.1 --directory demos/share
   ```
   ثم `http://127.0.0.1:5174/EduCore-UI-Demo.html`.
3. للتعديل: فك الـ zip → عدّل المصدر → شغّل سيرفر محلي على المجلد المفكوك.
4. لو الديمو باين قديم: زر **تصفير الديمو** جوه الواجهة.

### حسابات التجربة

| الدور | الإيميل | الباسورد |
| --- | --- | --- |
| مدير السنتر | `teacher@educore.local` | `Teacher123!` |
| مدرس عربي | `arabic@educore.local` | `Arabic123!` |
| مدرس كيمياء | `chem@educore.local` | `Chem123!` |
| سكرتيرة | `secretary@educore.local` | `Sec123!` |
| معلم مستقل | `solo@educore.local` | `Solo123!` |
| طالب | `student@educore.local` | `Student123!` |

الديمو بروتوتايب (localStorage) — مش مربوط بالـ API. الهدف اعتماد الفلووز قبل بناء الفرونت الجديد.

## تيم الواجهة → الباك إند

بعد اعتماد الفلووز، ابنِ العميل الجديد ضد:

- عقود: `src/EduCore.Contracts`
- مسارات: `src/EduCore.Api/Features/`
- OpenAPI (Development): `http://localhost:8082/openapi/v1.json`
- Auth: `DEMO-1.md` في جذر الريبو (`POST /api/v1/auth/token` أو cookie `educore.sid` + CSRF)

```bash
docker compose up -d postgres s3mock
docker compose --profile setup run --rm migrate
docker compose --profile setup run --rm --no-deps configure-db
docker compose up --build -d
curl --fail http://localhost:8082/health/ready
```

## تيم الداتابيس → الباك إند

1. اقرأ `HANDOFF-DATABASE.md` (Teacher / `group.teacher_id` / عزل داخل السنتر).
2. طبّق عبر migrations في `src/EduCore.Infrastructure/Persistence/Migrations` و`db/rls.sql` / `db/roles.sql`.
3. الانتجريشن مع الـ API على نفس `Features/` — نفس الفرع.
