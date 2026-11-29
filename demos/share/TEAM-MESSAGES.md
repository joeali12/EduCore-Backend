# رسائل جاهزة للإرسال (نسخ سريع)

الفرع المشترك: **`last-demo`**  
https://github.com/joeali12/EduCore-Backend/tree/last-demo  

التفاصيل الكاملة لكل تيم: `HANDOFF-DATABASE.md` · `HANDOFF-FRONTEND.md` · `HANDOFF-AI.md`

---

## تيم الداتابيس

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

---

## تيم الواجهة / الفرونت إند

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

---

## تيم الـ AI

```
السلام عليكم تيم الـ AI،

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
