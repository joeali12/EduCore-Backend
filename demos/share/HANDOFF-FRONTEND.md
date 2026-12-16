# Handoff — تيم الواجهة / الفرونت إند

**الفرع:** `last-demo`  
**الريبو:** https://github.com/joeali12/EduCore-Backend/tree/last-demo  
**المجلد:** `demos/share/`

**الهدف:** اعتماد فلووز المنتج من الديمو، ثم بناء **فرونت جديد** يتكامل مع باك إند `.NET` على نفس الفرع.  
مفيش harness فرونت قديم في الريبو (`frontend-test` / `frontend-workspace` اتشالوا).

---

## الأولويات (بالترتيب)

1. **P0 —** مراجعة واعتماد الفلووز من `EduCore-UI-Demo.html` (أدمن / مدرس / سكرتيرة / طالب / مستقل)
2. **P0 —** بناء عميل جديد ضد الـ API الحقيقي (مش localStorage)
3. **P0 —** Auth: Cookie BFF **أو** Bearer JWT حسب نوع العميل (انظر `DEMO-1.md`)
4. **P1 —** شاشات حسب العقود الموجودة: مجموعات، طلاب، حضور، فواتير/تحصيل، امتحانات، ملفات
5. **P1 —** احترام حدود الأدوار (بعد ما الداتابيس يكمّل Teacher scope) — لا تفترض إن المدرس يرى كل السنتر
6. **P2 —** تكامل لاحق مع AI: مسودة امتحان المدرس عبر `.NET`؛ كويز/تلميح الطالب عبر AI-Final (مش عبر الـ .NET)

---

## إيه اللي هتلاقوه في `demos/share`

| ملف | الغرض |
|---|---|
| `EduCore-UI-Demo.html` | ديمو موحّد شغّال للمعاينة |
| `EduCore-UI-Demo-source.zip` | مصدر منفصل للتعديل السريع على البروتوتايب |
| `README.md` | عرض الديمو + حسابات التجربة + bring-up |
| `HANDOFF-DATABASE.md` | فجوات DB اللي هتأثر على الـ UX (Teacher / عزل) |
| `HANDOFF-AI.md` | حدود شغل الـ AI (مسودة امتحان vs كويز/تلميح) |

### حسابات التجربة (الديمو فقط — localStorage)

| الدور | الإيميل | الباسورد |
|---|---|---|
| مدير السنتر | `teacher@educore.local` | `Teacher123!` |
| مدرس عربي | `arabic@educore.local` | `Arabic123!` |
| مدرس كيمياء | `chem@educore.local` | `Chem123!` |
| سكرتيرة | `secretary@educore.local` | `Sec123!` |
| معلم مستقل | `solo@educore.local` | `Solo123!` |
| طالب | `student@educore.local` | `Student123!` |

**مهم:** حسابات الديمو ≠ حسابات seed الـ API بالضرورة. للـ API استخدموا حسابات التوثيق في `DEMO-1.md` / seeds.

---

## المطلوب منكم بالتفصيل

### أ) من الديمو (مرجع UX فقط)
- بوابات: Owner، Teacher، Secretary، Student، Solo teacher
- عزل بصري بين مدرسين نفس السنتر
- F6 تحصيل، محتوى، امتحانات، واجبات، جداول مجموعات
- الديمو **مش** مربوط بالـ API — متبنيوش عليه كـ production client

### ب) الانتجريشن مع الباك إند
ابنوا الفرونت الجديد ضد:

| مورد | المسار |
|---|---|
| عقود TypeScript/C# DTOs | `src/EduCore.Contracts` |
| مسارات الـ API (layered Features) | `src/EduCore.Api/Features/` |
| OpenAPI (Development) | `http://localhost:8082/openapi/v1.json` |
| Auth cookie | `educore.sid` (HttpOnly) + CSRF `X-CSRF-Token` على الكتابة |
| Auth JWT (API clients) | `POST /api/v1/auth/token`، refresh، logout — تفاصيل `DEMO-1.md` |
| Owner → مساحة مدرس | هيدر `X-EduCore-Act-As: {teacherUserId}` على الطلبات (يظهر في `GET /api/v1/auth/session`) |
| F6 تحصيل (Owner/Secretary) | `POST /api/v1/payments/f6-collect` + هيدر `Idempotency-Key` |
| CORS / أصل محلي | غالبًا `http://localhost:5173` (مضبوط في compose) |

### ج) تشغيل الباك إند محليًا

```bash
git fetch && git checkout last-demo
docker compose up -d postgres s3mock
docker compose --profile setup run --rm migrate
docker compose --profile setup run --rm --no-deps configure-db
docker compose up --build -d
curl --fail http://localhost:8082/health/ready
```

### د) تنسيق مع الفرق التانية
- **داتابيس:** `Teacher` + `groups.teacher_id` + RLS على `last-demo` — المدرس يشوف مجموعاته فقط؛ الأدمن يدخل مساحة مدرس عبر `X-EduCore-Act-As`
- **AI:** مسودة امتحان مدرس = `POST /api/v1/ai/exams` (اختياريًا مع `sourceMaterial`). كويز الطالب + تلميح = منتج AI-Final منفصل — **متبنيوش quiz/hint على .NET**

---

## رسالة جاهزة للإرسال

```
السلام عليكم تيم الواجهة،

فرع العمل: last-demo
https://github.com/joeali12/EduCore-Backend/tree/last-demo

ابدأوا من:
- demos/share/HANDOFF-FRONTEND.md
- demos/share/EduCore-UI-Demo.html (اعتماد الفلووز)
- demos/share/EduCore-UI-Demo-source.zip (مصدر البروتوتايب)

المطلوب:
1) مراجعة واعتماد بوابات الديمو
2) بناء فرونت جديد يتكامل مع الـ API على نفس الفرع
   Contracts: src/EduCore.Contracts
   Features: src/EduCore.Api/Features/
   OpenAPI: http://localhost:8082/openapi/v1.json
   Auth: cookie BFF أو JWT — التفاصيل في DEMO-1.md

ملاحظات:
- مفيش frontend-test في الريبو؛ العميل الجديد برّه/منفصل
- الديمو localStorage مش مربوط بالـ API
- كويز/تلميح الطالب على AI-Final مش على .NET

أي سؤال على التشغيل المحلي في demos/share/README.md
```
