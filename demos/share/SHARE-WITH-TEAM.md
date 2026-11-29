# مشاركة الديمو مع التيم / الفرونتند

## إيه اللي في `demos/share`؟

| الملف | لمن؟ | ليه؟ |
|---|---|---|
| `EduCore-UI-Demo.html` | الكل (عرض سريع) | ملف واحد فيه كل الواجهة الشغّالة — افتحه في Chrome |
| `EduCore-UI-Demo-source.zip` | تيم الفرونتند | المصدر منفصل (`index.html` + `app.js` + `store.js` + `styles.css`) عشان يعدّلوا عليه |
| `HANDOFF-DATABASE.md` | تيم الداتابيس | فجوات السكيمة والعزل |
| `README.md` | الكل | خريطة الانتجريشن مع الباك إند |

## طريقة العرض

1. **الأسهل للتيم:** افتح `EduCore-UI-Demo.html` من هذا المجلد في Chrome  
   - لو المتصفح منع `file://`: من جذر الريبو:
     ```bash
     python3 -m http.server 5174 --bind 127.0.0.1 --directory demos/share
     ```
     ثم افتح `http://127.0.0.1:5174/EduCore-UI-Demo.html`.

2. **للتعديل:** فك `EduCore-UI-Demo-source.zip` → عدّل `app.js` / `store.js` → شغّل سيرفر محلي على المجلد المفكوك.

## حسابات التجربة

| الدور | الإيميل | الباسورد |
|---|---|---|
| مدير السنتر | `teacher@educore.local` | `Teacher123!` |
| مدرس عربي | `arabic@educore.local` | `Arabic123!` |
| مدرس كيمياء | `chem@educore.local` | `Chem123!` |
| سكرتيرة | `secretary@educore.local` | `Sec123!` |
| معلم مستقل | `solo@educore.local` | `Solo123!` |
| طالب | `student@educore.local` | `Student123!` |

لو الديمو باين قديم عند حد: زر **تصفير الديمو** جوه الواجهة.

## ملاحظة للفرونتند

- ده **بروتوتايب UI تفاعلي** (localStorage) — مش مربوط بالـ API الحقيقي.
- الهدف: اعتماد الفلووز والصلاحيات والتصميم قبل بناء الفرونت الجديد على الـ API.
- بعد الاعتماد: اربط العميل الجديد بـ `src/EduCore.Contracts` + `src/EduCore.Api/Features/` + auth في `DEMO-1.md` (انظر `README.md` في هذا المجلد).
