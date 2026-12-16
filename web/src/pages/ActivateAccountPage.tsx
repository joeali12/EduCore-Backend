import { useEffect, useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { useApiAuthentication, useAuth } from "../contexts/AuthContext";
import { activateManagedPreviewAccount } from "../services/preview-accounts";
import { Celebration } from "../components/Celebration";
import { EduCoreLogoMark } from "../components/EduCoreLogo";

export function ActivateAccountPage() {
  const navigate = useNavigate();
  const { activateStudentApi } = useAuth();
  const params = new URLSearchParams(window.location.search);
  const [username, setUsername] = useState(() => params.get("username") || "");
  const [token] = useState(() => params.get("token") || "");
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [error, setError] = useState("");
  const [activated, setActivated] = useState(false);
  const [showCelebration, setShowCelebration] = useState(false);
  const [activating, setActivating] = useState(false);

  useEffect(() => {
    if (!showCelebration) return;
    const timeout = window.setTimeout(() => setShowCelebration(false), 2600);
    return () => window.clearTimeout(timeout);
  }, [showCelebration]);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError("");
    if (password.length < 12) { setError("كلمة المرور لازم تكون ١٢ حرف على الأقل."); return; }
    if (password !== confirmPassword) { setError("كلمتا المرور مش متطابقتين."); return; }
    setActivating(true);
    try {
      if (useApiAuthentication) {
        if (!token) { setError("رابط التفعيل ناقص. اطلبه من المدرس تاني."); return; }
        await activateStudentApi(username, token, password);
      } else {
        const success = await activateManagedPreviewAccount(username, password);
        if (!success) { setError("اسم المستخدم غير موجود أو الحساب اتفعل قبل كده. راجع المدرس."); return; }
      }
      setActivated(true);
      setShowCelebration(true);
      window.setTimeout(() => navigate("/app/home"), 1600);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر تفعيل الحساب. جرّب تاني.");
    } finally {
      setActivating(false);
    }
  };

  const loginUrl = `/login?mode=managed&username=${encodeURIComponent(username.trim())}`;
  return <div className="login-layout">
    {showCelebration && <Celebration impact message="حسابك اتفعل!" />}
    <section className="login-story">
      <div className="brand large"><EduCoreLogoMark /><div><b>EduCore</b><span>التعليم أوضح</span></div></div>
      <div className="story-copy"><span className="eyebrow">حسابك التعليمي</span><h1>فعّل حسابك<br />وابدأ من هنا.</h1><p>استخدم اسم المستخدم اللي استلمته من المدرس، واختار كلمة مرور لحسابك.</p></div>
      <div className="story-foot"><span className="ms" aria-hidden="true">key</span> التفعيل مربوط بمجموعتك في السنتر</div>
    </section>
    <section className="login-panel">
      {activated ? <div className="signup-success"><span className="success-mark ms" aria-hidden="true">check_circle</span><h2>حسابك اتفعل</h2><p>اسم المستخدم بتاعك: <b dir="ltr">{username}</b></p><Link className="button primary full" to={loginUrl}>دخول لبوابتك</Link></div> : <>
        <div className="login-heading"><span className="eyebrow">تفعيل حساب جديد</span><h2>اعمل كلمة مرور لحسابك</h2><p>المدرس أنشأ لك اسم المستخدم. اكتبه هنا وكمّل التفعيل.</p></div>
        <form className="signup-form" onSubmit={submit}>
          <label className="field-label">اسم المستخدم<input className="input" value={username} onChange={(event) => setUsername(event.target.value)} required autoComplete="username" dir="ltr" /></label>
          <label className="field-label">كلمة المرور<input className="input" type="password" value={password} onChange={(event) => setPassword(event.target.value)} required minLength={12} autoComplete="new-password" /></label>
          <label className="field-label">تأكيد كلمة المرور<input className="input" type="password" value={confirmPassword} onChange={(event) => setConfirmPassword(event.target.value)} required minLength={12} autoComplete="new-password" /></label>
          {error && <div className="inline-notice error-notice" role="alert">{error}</div>}
          <button className="button primary full" type="submit" disabled={activating}>{activating && <span className="ms loading-symbol" aria-hidden="true">progress_activity</span>}{activating ? "جاري تفعيل الحساب…" : "حفظ كلمة المرور"}</button>
        </form>
        <p className="auth-switch">عندك حساب بالفعل؟ <Link to="/login">سجّل الدخول باسم المستخدم</Link></p>
      </>}
    </section>
  </div>;
}
