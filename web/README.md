# EduCore web — ديمو VOLTIQ

واجهة React مربوطة بالـ API. تتثبت من المتصفح (PWA) وعلى الديسكتوب (Tauri) من غير ستور أبل/جوجل.

## ويب محلي

```bash
cd web
npm ci
npm run dev
```

http://127.0.0.1:5173 — صفحة التحميل: http://127.0.0.1:5173/download

## تثبيت على الموبايل (من غير ستور)

افتح الموقع في كروم → القائمة → إضافة إلى الشاشة الرئيسية.

## ديسكتوب (ملف تحميل لموقع VOLTIQ)

على ويندوز (أو من GitHub Actions `desktop.yml`):

```bash
cd web
npm ci
npm run desktop:build
npm run desktop:publish
```

الملفات تستقر في `public/downloads/`:

- `EduCore-VOLTIQ-Windows-Setup.exe`
- `EduCore-VOLTIQ.AppImage`

ارفع المجلد على موقع الشركة، أو خلّي نفس الصفحة `/download` تقدّمهم.

البناء اليدوي على لينكس يحتاج مكتبات WebKitGTK. ويندوز يُبنى من جهاز ويندوز أو من الـ workflow.

البرنامج النازل يتكلم مع `http://127.0.0.1:8082/api/v1` إلا لو اتضبط عنوان السيرفر من صفحة التحميل.
