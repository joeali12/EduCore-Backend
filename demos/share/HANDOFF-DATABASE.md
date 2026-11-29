# Handoff — تيم الداتابيس

**الفرع:** `last-demo`  
**الريبو:** https://github.com/joeali12/EduCore-Backend/tree/last-demo  
**المجلد:** `demos/share/`

**الهدف:** ربط فلووز ديمو الواجهة بالسكيمة الحالية (أو تعديلات عليها) بحيث **ما حدش يشوف بيانات التاني** — خصوصًا عزل المدرسين جوه نفس السنتر.

معاينة الفلووز: `EduCore-UI-Demo.html` + `EduCore-UI-Demo-source.zip`  
خريطة عامة: `README.md` في نفس المجلد.

---

## الأولويات (بالترتيب)

1. **P0 — Role `Teacher` + ربط المجموعة بمدرس** (`groups.teacher_id` أو `group_staff`)
2. **P0 — عزل داخل EducationCenter:** مدرس عربي ما يشوفش بيانات/محتوى/امتحانات/طلاب مدرس كيمياء
3. **P1 —** فلترة teacher-scope في الـ services + RLS إضافي إن لزم
4. **P1 —** مطابقة صلاحيات الديمو مع `PermissionNames` (محتوى / امتحانات / أولياء / roster)
5. **P2 —** مواعيد المجموعة (`schedule.days[]` + `time`)
6. **P2 —** إعلانات / واجبات مصوّرة / إشارات تشغيلية مربوطة بـ `group_id`

---

## 1) الصورة الكلية (Tenancy)

| نوع المساحة في الديمو | المقابل في DB الحالي | ملاحظة |
|---|---|---|
| سنتر الفاتح (مدير + مدرسين + سكرتيرة + طلاب) | `TenantType = EducationCenter` | كل اللي جواه `tenant_id` واحد |
| معلم مستقل (أ/ سارة) | `TenantType = PrivateTeacher` | tenant لوحده — عزل كامل عن السنتر |
| عزل سنتر ↔ سنتر تاني / مستقل | موجود عبر **RLS على `tenant_id`** | شغّال — يتفضل |

**الفجوة الكبيرة:** جوه السنتر الواحد الديمو بيعزل مدرس عربي عن مدرس كيمياء. السكيمة الحالية: `MembershipRole` = `Owner` | `Secretary` فقط — **مفيش `Teacher`**, والمجموعة **مفيهاش `teacher_id`**.

---

## 2) الأدوار (مين يشوف إيه)

### أ) مدير السنتر (`Owner` داخل EducationCenter)
- كل المجموعات / المدرسين / التحصيل / أوامر السكرتيرة
- يضيف/يلغي مدرس، يربط مدرس بمجموعة، يضبط المواعيد
- «مساحة مدرس» = impersonation / acting-as (اختياري في الـ API؛ يُسجَّل في audit)
- الطلاب من جوه المجموعة — مش قائمة عامة ضخمة

### ب) مدرس تابع (Role جديد: `Teacher`)
- مجموعاته فقط (`group.teacher_id = me` أو جدول ربط)
- محتوى / واجبات / امتحانات / نتائج / إعلانات: scoped على مجموعاته
- طلاب مجموعاته (من غير مالية افتراضيًا)
- **ما يقدرش** يعدّل مواعيد المجموعة
- صلاحيات قابلة للتفعيل: رفع محتوى، امتحانات، أولياء، roster

### ج) سكرتيرة (`Secretary`)
- F6 تحصيل + يومية + رسائل أولياء من تنبيهات
- مش محتوى المواد ولا نتائج امتحانات مفصّلة

### د) معلم مستقل (`Owner` في PrivateTeacher)
- مدرس + أدمن لمساحته (مجموعات، طلاب، F6، محتوى، امتحانات)

### هـ) طالب
- محتوى/واجبات/امتحانات مجموعاته (`enrollment` نشط)

---

## 3) قواعد العزل

1. Tenant RLS يفضل كما هو  
2. داخل السنتر: كل query للمدرس تتصفى بمجموعاته  
3. Enrollment = مصدر عضوية المجموعة  
4. Finance: مش لمدرس السنتر افتراضيًا؛ أدمن + سكرتيرة + مستقل  
5. قبول إلزامي: مدرس كيمياء يطلب بيانات عربي → فاضي أو **403**

---

## 4) موجود vs مطلوب

| موجود | مطلوب منكم |
|---|---|
| `tenants` + RLS | Role `Teacher` |
| `memberships` + `permissions[]` | ربط صلاحيات الديمو / توسيع الكتالوج |
| `students`, `groups`, `enrollments` | `groups.teacher_id` أو `group_staff` |
| exams / finance / attendance / files | فلترة teacher-scope + RLS إضافي |
| — | schedule، announcements/assignments مصوّرة، operational signals |

صلاحيات قريبة: `files.upload`, `exams.*`, `notifications.send`, `students.read`, `finance.*`, `users.manage`, `groups.*`

---

## 5) سيناريوهات قبول

1. أدمن يضيف مدرس عربي ويربطه بمجموعة → يشوفها بس  
2. مدرس كيمياء ما يقدرش يقرأ فيديوهات/امتحانات/طلاب العربي  
3. أدمن يفتح مجموعة ويضيف طالب هناك (مش قائمة عامة)  
4. أدمن/مستقل/سكرتيرة: F6 تحصيل + رسالة ولي أمر  
5. مستقل: مجموعة بمواعيد بدون مادة منفصلة  
6. طالب في مجموعتين يشوف الاتنين؛ كل مدرس يشوفه في مجموعته بس

---

## 6) إزاي تعملوا انتجريشن مع الباك إند

1. Checkout فرع `last-demo` وشغّلوا الستاك (من README الجذري / `demos/share/README.md`).  
2. طبّقوا التعديلات عبر:
   - EF migrations: `src/EduCore.Infrastructure/Persistence/Migrations`
   - `db/rls.sql`, `db/roles.sql`
3. الـ API المرجعي بعد التغيير: `src/EduCore.Api/Features/` (Academic / Exams / Finance / Learning…).  
4. نسّقوا مع تيم الفرونت على عقود `src/EduCore.Contracts` بعد ما الـ Teacher scope يبقى جاهز.

---

## 7) رسالة جاهزة للإرسال

```
السلام عليكم تيم الداتابيس،

فرع العمل: last-demo
https://github.com/joeali12/EduCore-Backend/tree/last-demo

ابدأوا من:
demos/share/HANDOFF-DATABASE.md
وعاينة الفلووز: demos/share/EduCore-UI-Demo.html

المطلوب الأساسي:
1) إضافة Role = Teacher
2) ربط المجموعة بمدرس (teacher_id أو جدول ربط)
3) عزل داخل السنتر: مدرس المادة أ ما يشوفش بيانات ب
مع الحفاظ على RLS بين الـ tenants

نفّذوا عبر EF migrations + db/rls.sql / db/roles.sql
ومرّوا سيناريوهات القبول في الهاندوف (قسم 5).

أي سؤال على العقود/الـ API: src/EduCore.Api/Features/ و src/EduCore.Contracts
```
