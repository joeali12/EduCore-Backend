import { useEffect, useRef, useState, type FormEvent } from "react";
import { useNavigate } from "react-router-dom";
import { Link } from "react-router-dom";
import { useApiAuthentication, useAuth } from "../contexts/AuthContext";
import type { Role } from "../types";
import { Celebration } from "../components/Celebration";
import { EduCoreLogoMark } from "../components/EduCoreLogo";

const profiles: { role: Role; title: string; caption: string; icon: string }[] = [
  { role: "admin", title: "مدير السنتر", caption: "إشراف وإدارة", icon: "domain" },
  { role: "teacher", title: "مدرس", caption: "محتوى وامتحانات", icon: "co_present" },
  { role: "solo", title: "معلم مستقل", caption: "مساحة تعليمية كاملة", icon: "person" },
];

export function LoginPage() {
  const { user, loginPreview, loginApi, loginManagedPreview, loading, error } = useAuth();
  const navigate = useNavigate();
  const loginInProgress = useRef(false);
  const [selected, setSelected] = useState<Role>("teacher");
  const [managedLogin, setManagedLogin] = useState(() => new URLSearchParams(window.location.search).get("mode") === "managed");
  const [email, setEmail] = useState(useApiAuthentication ? "" : new URLSearchParams(window.location.search).get("username") || "chem@educore.local");
  const [password, setPassword] = useState("");
  const [celebrating, setCelebrating] = useState(false);
  useEffect(() => {
    if (user && !loginInProgress.current) navigate("/app/home", { replace: true });
  }, [user, navigate]);
  const celebrateAndNavigate = () => {
    setCelebrating(true);
    window.setTimeout(() => navigate("/app/home"), 2500);
  };
  const login = async (event?: FormEvent) => {
    event?.preventDefault();
    if (useApiAuthentication) {
      loginInProgress.current = true;
      try { await loginApi(email, password); celebrateAndNavigate(); } catch { loginInProgress.current = false; }
    } else if (managedLogin) {
      loginInProgress.current = true;
      try { await loginManagedPreview(email, password); celebrateAndNavigate(); } catch { loginInProgress.current = false; }
    } else {
      loginInProgress.current = true;
      loginPreview(selected);
      celebrateAndNavigate();
    }
  };
  const loginPreviewRole = (role: Role) => { loginInProgress.current = true; setSelected(role); loginPreview(role); celebrateAndNavigate(); };
  return (
    <div className="login-layout">
      {celebrating && <Celebration impact message={`أهلًا ${user?.name || "بيك"}`} />}
      <section className="login-story">
        <div className="brand large"><EduCoreLogoMark /><div><b>EduCore</b><span>التعليم أوضح</span></div></div>
        <div className="story-copy"><span className="eyebrow">منصة تعليمية متكاملة</span><h1>مساحة واحدة<br />للتعليم اللي يفرق.</h1><p>نظّم يومك الدراسي، تابع تقدمك، وخلي المذاكرة أقرب للفهم.</p></div>
        <div className="story-foot"><span className="ms" aria-hidden="true">auto_awesome</span> مساحة تعليمية للمدرس والطالب والإدارة</div>
      </section>
      <section className="login-panel">
        <div className="login-heading"><span className="eyebrow">أهلاً بعودتك</span><h2>تسجيل الدخول</h2><p>{useApiAuthentication ? "سجّل الدخول بحساب EduCore الخاص بك." : "اختار بوابة المعاينة لعرض صفحات الدور."}</p></div>
        <form onSubmit={login}>
          <label className="field-label">{managedLogin || useApiAuthentication ? "البريد أو اسم المستخدم" : "البريد الإلكتروني"}<input className="input" type="text" value={email} onChange={(event) => setEmail(event.target.value)} autoComplete="username" required={useApiAuthentication || managedLogin} /></label>
          {(useApiAuthentication || managedLogin) && <label className="field-label">كلمة المرور<input className="input" type="password" value={password} onChange={(event) => setPassword(event.target.value)} autoComplete="current-password" required /></label>}
          {!useApiAuthentication && !managedLogin && <label className="field-label">كلمة المرور<input className="input" type="password" value="Preview123!" autoComplete="current-password" readOnly /></label>}
          <button className="button primary full" type="submit" disabled={loading || celebrating}>{celebrating ? "تم تسجيل الدخول بنجاح" : loading ? "جارٍ استعادة الجلسة…" : useApiAuthentication || managedLogin ? "تسجيل الدخول" : "دخول للمعاينة"} <span className="ms" aria-hidden="true">arrow_back</span></button>
        </form>
        {error && <div className="inline-notice" role="alert">{error}</div>}
        {!useApiAuthentication && !managedLogin && <>
        <div className="divider"><span>أو استكشف بوابة حسب دورك</span></div>
        <div className="profile-grid">
          {profiles.map((profile) => <button type="button" key={profile.role} disabled={celebrating} className={"profile-choice" + (selected === profile.role ? " selected" : "")} onClick={() => loginPreviewRole(profile.role)}>
            <span className="profile-icon ms" aria-hidden="true">{profile.icon}</span><span><b>{profile.title}</b><small>{profile.caption}</small></span><span className="ms choice-arrow" aria-hidden="true">chevron_left</span>
          </button>)}
        </div>
        </>}
        <p className="login-note">{useApiAuthentication ? "تسجيل الدخول يستخدم جلسة آمنة من الباك إند." : "نسخة واجهات تجريبية · البيانات المعروضة للتوضيح"}</p>
        {!useApiAuthentication && <p className="auth-switch">{managedLogin ? "عايز تدخل للمعاينة؟" : "عندك اسم مستخدم من المدرس؟"} <button className="auth-switch-button" type="button" onClick={() => { setManagedLogin(!managedLogin); setPassword(""); setEmail(""); }}>{managedLogin ? "اختار دور معاينة" : "دخول باسم المستخدم"}</button></p>}
        <p className="auth-switch">{useApiAuthentication ? "أول مرة؟" : "أول مرة تستخدم EduCore؟"} <Link to="/signup">{useApiAuthentication ? "أنشئ مساحة جديدة" : "أنشئ حسابًا جديدًا"}</Link></p>
      </section>
    </div>
  );
}
