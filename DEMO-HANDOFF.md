# EduCore | VOLTIQ — Demo Handoff Guide

هذا الدليل لتشغيل نفس النسخة الحالية بالظبط (الكود + نفس بيانات الداتابيز + Volt IQ).

## المتطلبات (Prerequisites)
1. **Docker & Docker Compose** (Docker Desktop على Windows/Mac أو Docker Engine على Linux).
2. **Ollama** (من https://ollama.com) لتشغيل محرك `Volt IQ` محلياً (`gemma3:4b`).
3. **Python 3.12** لتشغيل خدمة الذكاء الاصطناعي المحلية (`educore-ai-service`).

## التشغيل بضغطة واحدة (One-Command Startup)

### على Linux / macOS:
```bash
git clone -b version-1 https://github.com/joeali12/EduCore-Backend.git
cd EduCore-Backend
chmod +x start-demo.sh
./start-demo.sh
```

### على Windows (PowerShell):
```powershell
git clone -b version-1 https://github.com/joeali12/EduCore-Backend.git
cd EduCore-Backend
.\start-demo.ps1
```

## إعادة ضبط قاعدة البيانات لنفس لقطة الديمو الأصلية
- **Linux / macOS:** `./start-demo.sh --restore-db`
- **Windows:** `.\start-demo.ps1 -RestoreDb`

سيتم تحميل اللقطة من `db/demo-snapshot.sql` تلقائياً (11 طالب نشط، 3 مجموعات، الفواتير والتحصيل، الامتحان التجريبي، وحسابات الدخول التجريبية).

## الروابط بعد التشغيل
- **المنصة (الويب):** http://localhost:5173
- **الـ API (.NET 10):** http://localhost:8082
- **محرك Volt IQ (FastAPI):** http://localhost:8000
