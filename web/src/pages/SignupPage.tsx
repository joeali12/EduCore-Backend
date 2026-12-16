import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useNavigate } from "react-router-dom";
import { useApiAuthentication, useAuth } from "../contexts/AuthContext";
import { authService } from "../services";
import type { Role } from "../types";
import { Celebration } from "../components/Celebration";
import { EduCoreLogoMark } from "../components/EduCoreLogo";

type SignupStep = "role" | "accountType" | "subject" | "features" | "account";

const roleChoices: { id: Role; title: string; description: string; icon: string }[] = [
  { id: "teacher", title: "مدرس", description: "إدارة مجموعات وشرح ومتابعة", icon: "co_present" },
  { id: "admin", title: "إدارة مركز تعليمي", description: "إشراف على المركز والفريق", icon: "domain" },
];

const accountTypes: Record<Role, { id: string; title: string; description: string; icon: string }[]> = {
  student: [
    { id: "center_student", title: "طالب في مركز تعليمي", description: "تابع مجموعاتك ومواعيدك ومحتوى المدرسين.", icon: "domain" },
    { id: "independent_student", title: "طالب مستقل", description: "استخدم مساحة للمذاكرة والمراجعة الذاتية.", icon: "person" },
  ],
  teacher: [
    { id: "center_teacher", title: "مدرس في مركز تعليمي", description: "اشتغل مع مركز ومجموعاته وطلابه.", icon: "domain" },
    { id: "independent_teacher", title: "مدرس مستقل", description: "أدر مجموعاتك ومحتواك بنفسك.", icon: "person" },
  ],
  solo: [
    { id: "center_teacher", title: "مدرس في مركز تعليمي", description: "اشتغل مع مركز ومجموعاته وطلابه.", icon: "domain" },
    { id: "independent_teacher", title: "مدرس مستقل", description: "أدر مجموعاتك ومحتواك بنفسك.", icon: "person" },
  ],
  secretary: [
    { id: "reception", title: "استقبال وتنظيم", description: "تابع المجموعات والحضور وطلبات أولياء الأمور.", icon: "support_agent" },
    { id: "collections", title: "تحصيل ومتابعة مالية", description: "سجّل التحصيلات وراجع اليومية.", icon: "payments" },
  ],
  admin: [
    { id: "center_owner", title: "مالك مركز تعليمي", description: "أدر المركز والصلاحيات والتحصيل.", icon: "domain" },
    { id: "center_manager", title: "مدير / مشرف", description: "تابع التشغيل والفريق والمجموعات.", icon: "manage_accounts" },
  ],
};

const featureChoices: Record<Role, { id: string; title: string; description: string; icon: string }[]> = {
  student: [
    { id: "study_ai", title: "مساعد المذاكرة (Volt IQ)", description: "شرح ومراجعة للمقررات", icon: "auto_awesome" },
    { id: "course_content", title: "المذكرات والفيديوهات", description: "محتوى المواد في مكان واحد", icon: "menu_book" },
    { id: "exams", title: "الامتحانات", description: "حل ومتابعة الاختبارات", icon: "quiz" },
  ],
  teacher: [
    { id: "groups", title: "المجموعات والطلاب", description: "تنظيم الفصول ومتابعة الطلاب", icon: "groups" },
    { id: "content", title: "رفع المحتوى", description: "مذكرات وملفات وفيديوهات", icon: "cloud_upload" },
    { id: "exams", title: "الامتحانات والنتائج", description: "إنشاء ومراجعة الامتحانات", icon: "quiz" },
    { id: "ai", title: "أدوات Volt IQ", description: "مساعدة ذكية في إعداد الامتحانات", icon: "auto_awesome" },
  ],
  solo: [
    { id: "groups", title: "المجموعات والطلاب", description: "تنظيم الفصول ومتابعة الطلاب", icon: "groups" },
    { id: "content", title: "رفع المحتوى", description: "مذكرات وملفات وفيديوهات", icon: "cloud_upload" },
    { id: "exams", title: "الامتحانات والنتائج", description: "إنشاء ومراجعة الامتحانات", icon: "quiz" },
    { id: "ai", title: "أدوات Volt IQ", description: "مساعدة ذكية في إعداد المحتوى", icon: "auto_awesome" },
  ],
  secretary: [
    { id: "collection", title: "التحصيل", description: "تسجيل ومراجعة المدفوعات", icon: "payments" },
    { id: "journal", title: "اليومية", description: "متابعة عمليات اليوم", icon: "receipt_long" },
    { id: "parents", title: "أولياء الأمور", description: "متابعة الرسائل والطلبات", icon: "forum" },
    { id: "groups", title: "المجموعات", description: "الاطلاع على المواعيد والقوائم", icon: "groups" },
  ],
  admin: [
    { id: "staff", title: "الفريق والصلاحيات", description: "إدارة العاملين والأدوار", icon: "badge" },
    { id: "groups", title: "المجموعات", description: "إدارة الفصول والمواعيد", icon: "groups" },
    { id: "collection", title: "التحصيل والتقارير", description: "متابعة الإيرادات والمدفوعات", icon: "payments" },
    { id: "ai", title: "مساعد Volt IQ", description: "مساندة الإدارة والتدريس والتعلّم", icon: "auto_awesome" },
  ],
};

const stepTitles: Record<SignupStep, string> = {
  role: "اختيار الدور", accountType: "نوع المساحة", subject: "المادة", features: "المميزات", account: "بيانات الحساب",
};

function InvitationSignup() {
  const [token, setToken] = useState("");
  const [fullName, setFullName] = useState("");
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [error, setError] = useState("");
  const [created, setCreated] = useState(false);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError("");
    if (password !== confirmPassword) { setError("كلمتا المرور مش متطابقتين."); return; }
    try {
      await authService.acceptInvitation(token, fullName, password);
      setCreated(true);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر تفعيل الحساب.");
    }
  };

  if (created) return <div className="signup-success"><span className="success-mark ms" aria-hidden="true">check_circle</span><h2>تم تفعيل حسابك</h2><p>تقدر دلوقتي تسجّل الدخول بالبريد وكلمة المرور.</p><Link className="button primary full" to="/login">اذهب لتسجيل الدخول</Link></div>;

  return <>
    <div className="login-heading"><span className="eyebrow">تفعيل الحساب</span><h2>كمّل بيانات دعوتك</h2><p>الـAPI الحالي بيفعّل الحسابات اللي وصلها دعوة من المركز.</p></div>
    <form className="signup-form" onSubmit={submit}>
      <label className="field-label">رمز الدعوة<input className="input" value={token} onChange={(event) => setToken(event.target.value)} required /></label>
      <label className="field-label">الاسم بالكامل<input className="input" value={fullName} onChange={(event) => setFullName(event.target.value)} required autoComplete="name" /></label>
      <label className="field-label">كلمة المرور<input className="input" type="password" value={password} onChange={(event) => setPassword(event.target.value)} required minLength={8} autoComplete="new-password" /></label>
      <label className="field-label">تأكيد كلمة المرور<input className="input" type="password" value={confirmPassword} onChange={(event) => setConfirmPassword(event.target.value)} required minLength={8} autoComplete="new-password" /></label>
      {error && <div className="inline-notice error-notice" role="alert">{error}</div>}
      <button className="button primary full" type="submit">تفعيل الحساب</button>
    </form>
    <p className="auth-switch">عندك حساب بالفعل؟ <Link to="/login">سجّل الدخول</Link></p>
  </>;
}

export function SignupPage() {
  const { user, registerPreview, registerApi } = useAuth();
  const navigate = useNavigate();
  const registrationInProgress = useRef(false);
  const [step, setStep] = useState<SignupStep>("role");
  const [role, setRole] = useState<Role | null>(null);
  const [accountType, setAccountType] = useState("");
  const [features, setFeatures] = useState<string[]>([]);
  const [fullName, setFullName] = useState("");
  const [centerName, setCenterName] = useState("");
  const [subject, setSubject] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [error, setError] = useState("");
  const [celebrating, setCelebrating] = useState(false);

  useEffect(() => {
    if (user && !registrationInProgress.current) navigate("/app/home", { replace: true });
  }, [user, navigate]);

  const activeRole = role || "student";
  const currentFeatures = featureChoices[activeRole];
  const isIndependentTeacher = role === "teacher" && accountType === "independent_teacher";
  const stepOrder: SignupStep[] = ["role", "accountType", ...(isIndependentTeacher ? ["subject" as const] : []), "features", "account"];
  const stepIndex = stepOrder.indexOf(step);

  const next = () => {
    setError("");
    if (step === "role" && !role) { setError("اختار الدور اللي هتستخدم EduCore من خلاله."); return; }
    if (step === "accountType" && !accountType) { setError("اختار نوع المساحة المناسب لك."); return; }
    if (step === "subject" && !subject.trim()) { setError("اكتب المادة اللي هتدرسها في مساحتك المستقلة."); return; }
    if (step === "features" && features.length === 0) { setError("اختار ميزة واحدة على الأقل عشان نجهز مساحتك."); return; }
    setStep(stepOrder[Math.min(stepIndex + 1, stepOrder.length - 1)]);
  };

  const back = () => {
    setError("");
    setStep(stepOrder[Math.max(stepIndex - 1, 0)]);
  };

  const toggleFeature = (id: string) => {
    setFeatures((selected) => selected.includes(id) ? selected.filter((item) => item !== id) : [...selected, id]);
  };

  const createAccount = async (event: FormEvent) => {
    event.preventDefault();
    setError("");
    if (password !== confirmPassword) { setError("كلمتا المرور مش متطابقتين."); return; }
    if (useApiAuthentication && password.length < 12) { setError("كلمة المرور ١٢ حرف على الأقل."); return; }
    const finalRole: Role = isIndependentTeacher ? "solo" : activeRole;
    const tenantName = (role === "admin" || accountType === "center_teacher" ? centerName.trim() : "") || `${fullName.trim()} — مساحة`;
    const type = isIndependentTeacher || accountType === "independent_teacher" ? "PrivateTeacher" : "EducationCenter";
    registrationInProgress.current = true;
    try {
      if (useApiAuthentication) {
        await registerApi({
          fullName: fullName.trim(),
          email: email.trim(),
          password,
          workspaceName: tenantName,
          type,
          role: finalRole,
          subject: subject.trim() || undefined,
        });
      } else {
        registerPreview(fullName.trim(), email.trim(), finalRole, accountType, features, tenantName, subject.trim() || undefined);
      }
      setCelebrating(true);
      const celebrationTime = window.matchMedia("(prefers-reduced-motion: reduce)").matches ? 2200 : 2600;
      window.setTimeout(() => navigate("/app/home"), celebrationTime);
    } catch (cause) {
      registrationInProgress.current = false;
      setError(cause instanceof Error ? cause.message : "تعذر إنشاء الحساب.");
    }
  };

  const activeRoleLabel = roleChoices.find((item) => item.id === role)?.title || "";

  return (
    <div className="login-layout">
      {celebrating && <Celebration impact message={`أهلًا بيك يا ${fullName.trim()}`} />}
      <section className="login-story">
        <div className="brand large"><EduCoreLogoMark /><div><b>EduCore</b><span>التعليم أوضح</span></div></div>
        <div className="story-copy"><span className="eyebrow">مساحة تناسب دورك</span><h1>اختار مساحتك،<br />خطوة بخطوة.</h1><p>هنظبط تجربة EduCore حسب دورك وطريقة استخدامك.</p></div>
        <div className="story-foot"><span className="ms" aria-hidden="true">person_add</span> إعداد سريع لمساحتك التعليمية</div>
      </section>
      <section className="login-panel signup-panel">
        {useApiAuthentication && new URLSearchParams(window.location.search).get("invite") === "1" ? <InvitationSignup /> : <>
          <div className="signup-stepper" aria-label="خطوات إنشاء الحساب">{stepOrder.map((item, index) => <div className={"signup-step-marker" + (index === stepIndex ? " active" : "") + (index < stepIndex ? " complete" : "")} key={item}><span>{index + 1}</span><small>{stepTitles[item]}</small></div>)}</div>
          <div className="login-heading signup-heading"><span className="eyebrow">الخطوة {stepIndex + 1} من {stepOrder.length}</span><h2>{step === "role" ? "هتستخدم EduCore بصفتك إيه؟" : step === "accountType" ? `إعداد مساحة ${activeRoleLabel}` : step === "subject" ? "هتدرّس مادة إيه؟" : step === "features" ? "إيه اللي محتاجه في مساحتك؟" : "بيانات حسابك"}</h2><p>{step === "role" ? "اختار الدور الأقرب لاستخدامك." : step === "accountType" ? "اختار نوع العمل أو الدراسة عشان نخصص المساحة." : step === "subject" ? "المادة دي هتكون تخصصك في مساحتك المستقلة." : step === "features" ? "اختار ميزة واحدة أو أكتر. تقدر تغير اختياراتك بعدين." : "آخر خطوة، وبعدها تقدر تدخل لمساحتك."}</p></div>

          <div className="signup-step-content" key={step}>
          {step === "role" && <div className="signup-choice-list">{roleChoices.map((item) => <button type="button" className={"signup-choice" + (role === item.id ? " selected" : "")} onClick={() => { setRole(item.id); setAccountType(""); setSubject(""); setFeatures([]); setError(""); }} key={item.id}><span className="signup-choice-icon ms" aria-hidden="true">{item.icon}</span><span className="signup-choice-copy"><b>{item.title}</b><small>{item.description}</small></span><span className="signup-radio" /></button>)}</div>}

          {step === "accountType" && <div className="signup-choice-list">{accountTypes[activeRole].map((item) => <button type="button" className={"signup-choice" + (accountType === item.id ? " selected" : "")} onClick={() => { setAccountType(item.id); if (item.id !== "independent_teacher") setSubject(""); setError(""); }} key={item.id}><span className="signup-choice-icon ms" aria-hidden="true">{item.icon}</span><span className="signup-choice-copy"><b>{item.title}</b><small>{item.description}</small></span><span className="signup-radio" /></button>)}</div>}

          {step === "subject" && <div className="signup-subject-step"><label className="field-label">مادتك الأساسية<input className="input" value={subject} onChange={(event) => { setSubject(event.target.value); setError(""); }} placeholder="مثال: الرياضيات أو اللغة العربية" autoComplete="off" required /></label><div className="helper-note"><span className="ms" aria-hidden="true">school</span> هتظهر المادة دي في مساحتك المستقلة بدل بيانات السنتر.</div></div>}

          {step === "features" && <div className="signup-feature-list">{currentFeatures.map((item) => { const selected = features.includes(item.id); return <button type="button" className={"signup-feature" + (selected ? " selected" : "")} onClick={() => toggleFeature(item.id)} key={item.id}><span className="signup-choice-icon ms" aria-hidden="true">{item.icon}</span><span className="signup-choice-copy"><b>{item.title}</b><small>{item.description}</small></span><span className="signup-check ms" aria-hidden="true">{selected ? "check_box" : "check_box_outline_blank"}</span></button>; })}</div>}

          {step === "account" && <form id="signup-final-form" className="signup-form" onSubmit={createAccount}>
            <label className="field-label">الاسم بالكامل<input className="input" value={fullName} onChange={(event) => setFullName(event.target.value)} required autoComplete="name" /></label>
            {(role === "admin" || accountType === "center_teacher") && <label className="field-label">اسم السنتر التعليمي<input className="input" value={centerName} onChange={(event) => setCenterName(event.target.value)} required placeholder="اكتب اسم السنتر اللي بتدرّس فيه" /></label>}
            <label className="field-label">البريد الإلكتروني<input className="input" type="email" value={email} onChange={(event) => setEmail(event.target.value)} required autoComplete="email" /></label>
            <label className="field-label">كلمة المرور{useApiAuthentication ? " (١٢+)" : ""}<input className="input" type="password" value={password} onChange={(event) => setPassword(event.target.value)} required minLength={useApiAuthentication ? 12 : 8} autoComplete="new-password" /></label>
            <label className="field-label">تأكيد كلمة المرور<input className="input" type="password" value={confirmPassword} onChange={(event) => setConfirmPassword(event.target.value)} required minLength={8} autoComplete="new-password" /></label>
          </form>}
          </div>

          {error && <div className="inline-notice error-notice signup-error" role="alert">{error}</div>}
          <div className="signup-actions">{stepIndex > 0 && <button type="button" className="button secondary" disabled={celebrating} onClick={back}>رجوع</button>}{step === "account" ? <button className="button primary" type="submit" form="signup-final-form" disabled={celebrating}>{celebrating ? "بنجهز مساحتك…" : "إنشاء الحساب والدخول"}<span className="ms" aria-hidden="true">{celebrating ? "progress_activity" : "arrow_back"}</span></button> : <button type="button" className="button primary" onClick={next}>متابعة<span className="ms" aria-hidden="true">arrow_back</span></button>}</div>
          <p className="auth-switch">عندك حساب بالفعل؟ <Link to="/login">سجّل الدخول</Link></p>
          {useApiAuthentication && <p className="auth-switch">معاك دعوة؟ <Link to="/signup?invite=1">فعّل الدعوة</Link></p>}
        </>}
      </section>
    </div>
  );
}
