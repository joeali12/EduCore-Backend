# API live wiring

الخدمات هنا بتتكلم مع `/api/v1` عبر بروكسي Vite/Nginx.

- `VITE_AUTH_MODE=api` و`VITE_API_BASE_URL=/api/v1`
- الدخول: `POST /auth/token` (JWT + refresh في localStorage)
- مساحة جديدة: `POST /auth/welcome`
- الامتحانات بالـ AI: `POST /ai/exams` مع `sourceMaterial` من الملف المحدد بعد قراءة PDF/DOCX/TXT
