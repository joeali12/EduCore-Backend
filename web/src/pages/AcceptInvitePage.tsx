import { useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { authService } from "../services/auth.service";
import { EduCoreLogoMark } from "../components/EduCoreLogo";

export function AcceptInvitePage() {
  const navigate = useNavigate();
  const params = new URLSearchParams(window.location.search);
  const [token, setToken] = useState(() => params.get("token") || "");
  const [fullName, setFullName] = useState(() => params.get("name") || "");
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState(false);
  const [error, setError] = useState("");
  const email = params.get("email") || "";
  const role = params.get("role") || "";
  const roleLabel = role === "Secretary" ? "السكرتارية" : role === "Teacher" ? "المدرس" : "الفريق";

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError("");
    if (!token.trim()) { setError("رمز الدعوة مطلوب."); return; }
    if (password.length < 12) { setError("كلمة المرور لازم تكون ١٢ حرف على الأقل."); return; }
    if (password !== confirmPassword) { setError("كلمتا المرور مش متطابقتين."); return; }
    setBusy(true);
    try {
      await authService.acceptInvitation(token.trim(), fullName.trim(), password);
      setDone(true);
      window.setTimeout(() => navigate("/login"), 1800);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر تفعيل الدعوة.");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="login-layout">
      <section className="login-story">
        <div className="brand large"><EduCoreLogoMark /><div><b>EduCore</b><span>التعليم أوضح</span></div></div>
        <div className="story-copy">
          <span className="eyebrow">دعوة انضمام رسمية</span>
          <h1>انضم لفريق<br />العمل الآن.</h1>
          <p>تمت دعوتك بصلاحية {roleLabel}. كمّل اسمك وكلمة المرور عشان تبدأ شغلك فورًا.</p>
        </div>
        <div className="story-foot"><span className="ms" aria-hidden="true">verified_user</span> عضوية مربوطة بصلاحيات السنتر</div>
      </section>
      <section className="login-panel">
        {done ? (
          <div className="signup-success">
            <span className="success-mark ms" aria-hidden="true">check_circle</span>
            <h2>تم تفعيل حسابك بنجاح</h2>
            <p>جاري تحويلك لصفحة تسجيل الدخول…</p>
            <Link className="button primary full" to="/login">تسجيل الدخول الآن</Link>
          </div>
        ) : (
          <>
            <div className="login-heading">
              <span className="eyebrow">تفعيل حساب {roleLabel}</span>
              <h2>قبول الدعوة</h2>
              <p>{email ? `الحساب المدعو: ${email}` : "أدخل بياناتك وتعيين كلمة المرور."}</p>
            </div>
            <form className="signup-form" onSubmit={(event) => { void submit(event); }}>
              <label className="field-label">الاسم بالكامل<input className="input" value={fullName} onChange={(e) => setFullName(e.target.value)} required placeholder="الاسم ثلاثي" /></label>
              {!params.get("token") && (
                <label className="field-label">رمز الدعوة<input className="input" value={token} onChange={(e) => setToken(e.target.value)} required dir="ltr" /></label>
              )}
              <label className="field-label">كلمة المرور<input className="input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} required minLength={12} autoComplete="new-password" /></label>
              <label className="field-label">تأكيد كلمة المرور<input className="input" type="password" value={confirmPassword} onChange={(e) => setConfirmPassword(e.target.value)} required minLength={12} autoComplete="new-password" /></label>
              {error && <div className="inline-notice error-notice" role="alert">{error}</div>}
              <button className="button primary full" type="submit" disabled={busy}>
                {busy ? "جاري التفعيل…" : "تفعيل الحساب والانضمام"}
              </button>
            </form>
            <p className="auth-switch">عندك حساب مفعّل؟ <Link to="/login">تسجيل الدخول</Link></p>
          </>
        )}
      </section>
    </div>
  );
}
