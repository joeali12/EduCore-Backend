import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { EduCoreLogoMark } from "../components/EduCoreLogo";
import { canInstallPwa, onPwaInstallAvailable, promptPwaInstall } from "../pwa";
import { resolveApiBase } from "../services/api-client";

const FILES = {
  windows: ["/downloads/EduCore-VOLTIQ-Windows-Setup.exe", "/downloads/EduCore-VOLTIQ-Windows.exe"],
  linux: ["/downloads/EduCore-VOLTIQ.AppImage", "/downloads/EduCore-VOLTIQ-linux"],
  mac: ["/downloads/EduCore-VOLTIQ.dmg"],
} as const;

function detectOs(): keyof typeof FILES {
  const ua = navigator.userAgent.toLowerCase();
  if (ua.includes("mac")) return "mac";
  if (ua.includes("linux")) return "linux";
  return "windows";
}

export function DownloadPage() {
  const [available, setAvailable] = useState<Record<string, string>>({});
  const [pwaReady, setPwaReady] = useState(canInstallPwa());
  const [apiBase, setApiBase] = useState(() => {
    try { return localStorage.getItem("educore.apiBase") || ""; }
    catch { return ""; }
  });
  const [saved, setSaved] = useState("");
  const recommended = detectOs();

  useEffect(() => {
    const stop = onPwaInstallAvailable(() => setPwaReady(true));
    void Promise.all(
      Object.entries(FILES).map(async ([key, hrefs]) => {
        for (const href of hrefs) {
          try {
            const response = await fetch(href, { method: "HEAD" });
            if (response.ok) return [key, href] as const;
          } catch { /* try next candidate */ }
        }
        return [key, ""] as const;
      }),
    ).then((rows) => setAvailable(Object.fromEntries(rows)));
    return stop;
  }, []);

  const saveApi = () => {
    const value = apiBase.trim().replace(/\/$/, "");
    if (value) localStorage.setItem("educore.apiBase", value);
    else localStorage.removeItem("educore.apiBase");
    setSaved(`الـ API الحالي: ${resolveApiBase()}`);
  };

  const card = (os: keyof typeof FILES, title: string, hint: string, icon: string) => {
    const href = available[os];
    return <article className={"download-card" + (os === recommended ? " recommended" : "")}>
      <span className="ms download-os-icon" aria-hidden="true">{icon}</span>
      <div><h3>{title}</h3><p>{hint}</p></div>
      {href
        ? <a className="button primary" href={href} download>تحميل</a>
        : <span className="button secondary" aria-disabled="true">الملف هيتضاف بعد البناء</span>}
    </article>;
  };

  return <div className="public-site download-site" dir="rtl">
    <header className="public-header">
      <Link to="/" className="public-brand"><EduCoreLogoMark /><span><b>EduCore</b><small>من VOLTIQ</small></span></Link>
      <nav><Link to="/">المنصة</Link><Link to="/signup">إنشاء مساحة</Link></nav>
      <div className="public-header-actions"><Link to="/login" className="button primary">تسجيل الدخول</Link></div>
    </header>
    <main className="download-main">
      <section className="download-hero">
        <img className="download-voltiq" src="/volt-iq-ai-mark.png" alt="VOLTIQ" />
        <span className="eyebrow light">ديمو للشركة — من غير ستور</span>
        <h1>حمّل EduCore على الجهاز، أو ثبّته من المتصفح.</h1>
        <p>نسخة عرض لعملاء VOLTIQ. ويندوز من رابط التحميل، والموبايل من نفس الموقع كأيقونة على الشاشة. أبل وجوجل بلاي مش مطلوبين.</p>
      </section>
      <section className="download-grid">
        {card("windows", "ويندوز", "ملف تثبيت للديمو. ويندوز ممكن يقول ناشر غير معروف — More info ثم Run anyway.", "desktop_windows")}
        {card("linux", "لينكس", "بعد التحميل: chmod +x EduCore-VOLTIQ-linux ثم شغّله. الباك لازم يكون على :8082.", "terminal")}
        {card("mac", "ماك", "اختياري للعروض على macOS.", "laptop_mac")}
      </section>
      <section className="download-web card">
        <div className="download-web-copy">
          <span className="ms" aria-hidden="true">install_mobile</span>
          <div>
            <h2>الموبايل والتابلت</h2>
            <p>افتح الموقع في كروم أو سفاري، ثم «إضافة إلى الشاشة الرئيسية». هتشتغل كبرنامج من غير المتجر.</p>
          </div>
        </div>
        <div className="download-web-actions">
          <Link className="button primary" to="/signup">افتح النسخة الويب</Link>
          {pwaReady && <button className="button secondary" type="button" onClick={() => { void promptPwaInstall(); }}>تثبيت على هذا الجهاز</button>}
        </div>
      </section>
      <section className="download-api card">
        <h2>عنوان سيرفر الديمو</h2>
        <p className="muted">لو هتشغّل البرنامج النازل على شبكة الشركة، حط عنوان الـ API هنا. فاضي = اللوكال <span dir="ltr">http://127.0.0.1:8082/api/v1</span></p>
        <div className="download-api-row">
          <input className="input" dir="ltr" placeholder="https://demo.voltiq.example/api/v1" value={apiBase} onChange={(event) => setApiBase(event.target.value)} />
          <button className="button primary" type="button" onClick={saveApi}>حفظ</button>
        </div>
        {saved && <div className="inline-notice">{saved}</div>}
      </section>
    </main>
    <footer className="public-footer">
      <span>منتج تعليمي من VOLTIQ — ارفع ملفات التحميل على موقع الشركة.</span>
    </footer>
  </div>;
}
