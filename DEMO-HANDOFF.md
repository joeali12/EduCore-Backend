# EduCore | VOLTIQ — Demo Handoff Guide

تشغيل نفس النسخة الحالية بالكامل (الكود + نفس بيانات الداتابيز + `Volt IQ`) بأمر واحد فقط، شامل تثبيت أي أدوات ناقصة.

---

## التشغيل الفوري بأمر واحد (يثبّت الأدوات ويشغّل كل شيء)

### على Linux / macOS:
```bash
curl -fsSL https://raw.githubusercontent.com/joeali12/EduCore-Backend/version-1/bootstrap.sh | bash
```

### على Windows (PowerShell):
```powershell
irm https://raw.githubusercontent.com/joeali12/EduCore-Backend/version-1/bootstrap.ps1 | iex
```

*(السكريبت بيثبت تلقائياً لو ناقص: `Git`, `Docker`, `Python 3.12`, `Ollama`، بيسحب موديل `gemma3:4b`، بيحمّل المشروع وبيستعيد لقطة قاعدة البيانات `db/demo-snapshot.sql`، وبيشغّل الـ Stack كله).*

---

## لو الأدوات متسطّبة بالفعل عندك:

### Linux / macOS:
```bash
git clone -b version-1 https://github.com/joeali12/EduCore-Backend.git && cd EduCore-Backend && chmod +x start-demo.sh && ./start-demo.sh
```

### Windows (PowerShell):
```powershell
git clone -b version-1 https://github.com/joeali12/EduCore-Backend.git; cd EduCore-Backend; .\start-demo.ps1
```

---

## بيانات الدخول التجريبية
- **مدير السنتر:** `teacher@educore.local` / `Teacher123!`

## إعادة ضبط قاعدة البيانات لنفس لقطة الديمو الأصلية
- **Linux / macOS:** `./start-demo.sh --restore-db`
- **Windows:** `.\start-demo.ps1 -RestoreDb`

## الروابط بعد التشغيل
- **المنصة (الويب):** http://localhost:5173
- **الـ API (.NET 10):** http://localhost:8082
- **محرك Volt IQ (FastAPI):** http://localhost:8000
