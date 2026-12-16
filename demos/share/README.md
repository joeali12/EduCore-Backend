# demos/share — نقطة الانتجريشن للفرق

**الفرع:** `last-demo`  
https://github.com/joeali12/EduCore-Backend/tree/last-demo  

الريبو هنا باك إند (+ AI S2S). مفيش harness فرونت قديم.

## هاندوف كل تيم

| تيم | الملف |
| --- | --- |
| الداتابيس | [`HANDOFF-DATABASE.md`](HANDOFF-DATABASE.md) |
| الواجهة / الفرونت | [`HANDOFF-FRONTEND.md`](HANDOFF-FRONTEND.md) |
| الـ AI | [`HANDOFF-AI.md`](HANDOFF-AI.md) |

## محتويات أخرى

| ملف | الغرض |
| --- | --- |
| `EduCore-UI-Demo.html` | معاينة بوابات المنتج (بروتوتايب) |
| `EduCore-UI-Demo-source.zip` | مصدر الديمو للتعديل |
| `README.md` (هذا الملف) | خريطة المجلد + عرض الديمو |

## عرض الديمو

1. افتح `EduCore-UI-Demo.html` في Chrome من هذا المجلد.
2. لو المتصفح منع `file://`:
   ```bash
   python3 -m http.server 5174 --bind 127.0.0.1 --directory demos/share
   ```
   ثم `http://127.0.0.1:5174/EduCore-UI-Demo.html`.
3. للتعديل: فك الـ zip → عدّل المصدر → سيرفر محلي على المجلد المفكوك.
4. لو الديمو باين قديم: زر **تصفير الديمو** جوه الواجهة.

### حسابات التجربة (الديمو فقط)

| الدور | الإيميل | الباسورد |
| --- | --- | --- |
| مدير السنتر | `teacher@educore.local` | `Teacher123!` |
| مدرس عربي | `arabic@educore.local` | `Arabic123!` |
| مدرس كيمياء | `chem@educore.local` | `Chem123!` |
| سكرتيرة | `secretary@educore.local` | `Sec123!` |
| معلم مستقل | `solo@educore.local` | `Solo123!` |
| طالب | `student@educore.local` | `Student123!` |

الديمو بروتوتايب (localStorage) — مش مربوط بالـ API.

## تشغيل الباك إند (للانتجريشن)

```bash
git fetch && git checkout last-demo
docker compose up -d postgres s3mock
docker compose --profile setup run --rm migrate
docker compose --profile setup run --rm --no-deps configure-db
docker compose up --build -d
curl --fail http://localhost:8082/health/ready
```

- عقود: `src/EduCore.Contracts`
- مسارات: `src/EduCore.Api/Features/`
- OpenAPI: `http://localhost:8082/openapi/v1.json`
- Auth: `DEMO-1.md`
- Owner → مساحة مدرس: هيدر `X-EduCore-Act-As: {teacherUserId}`
- F6 تحصيل: `POST /api/v1/payments/f6-collect` (+ `Idempotency-Key`)
