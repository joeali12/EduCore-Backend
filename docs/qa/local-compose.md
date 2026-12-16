# تشغيل محلي: مشروعان Compose منفصلان

لا تخلط قاعدة .NET مع قاعدة AI. لا تشغّل `docker compose down -v`.

## المشروع الرئيسي (.NET)

من جذر المستودع:

- الحاوية: `educore-postgres`
- المنفذ: `127.0.0.1:5435` → Postgres 17 لـ EduCore API
- S3 وهمي: `127.0.0.1:9000`
- API المتوقع: `http://127.0.0.1:8082`

## مشروع AI (`educore-ai-service/`)

```bash
docker compose -p educore-ai up -d
```

- الحاويات: `educore-ai-postgres`، `educore-ai-rabbitmq`، `educore-ai-redis`
- Postgres: `127.0.0.1:5436`
- RabbitMQ AMQP: `127.0.0.1:5673` (واجهة 15673)
- Redis: `127.0.0.1:6380`
- تطبيق Python على المضيف: `127.0.0.1:8000` (افتراضي `API_HOST=127.0.0.1`)
- Ollama على المضيف: `11434`

حدّث `educore-ai-service/.env` ليتوافق مع المنافذ الجديدة إن كان ما زال يشير إلى 5432/5672/6379. لا تنسخ أسرار الإنتاج.

## الواجهة

- Vite: `http://127.0.0.1:5173`
- وضع API الافتراضي: `VITE_AUTH_MODE=api`
- حسابات Preview المحلية تظهر فقط إذا `VITE_PREVIEW_ACCOUNTS=true`
