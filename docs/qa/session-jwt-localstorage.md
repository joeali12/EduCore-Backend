# قرار الجلسة: JWT في localStorage

تاريخ القرار: 2026-12-14

الواجهة الحالية (`web/src/services/token-store.ts`) تخزّن access/refresh في `localStorage` لأن عقد الـBackend المستخدم من SPA وTauri هو `POST /api/v1/auth/token` مع ترويسة Bearer. تحويل الجلسة إلى كوكي HttpOnly يتطلب تغيير CSRF/CORS ومسار سطح المكتب ويكسر تسجيل الدخول الحالي.

المخاطر: أي XSS على أصل الواجهة يمكنه قراءة التوكن.

التخفيف الحالي:

- CSP في `web/index.html`
- عدم إدخال HTML غير موثوق
- وضع Preview للحسابات التجريبية منفصل عن وضع API

المتبقي: مسار كوكي HttpOnly اختياري للويب فقط بعد عقد Backend صريح واختبارات Tauri.
