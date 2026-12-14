import { useEffect } from "react";
import { Link } from "react-router-dom";
import { EduCoreLogoMark } from "../components/EduCoreLogo";

const features = [
  ["auto_awesome", "مساعد تعليمي ذكي", "مذاكرة واختبارات مرتبطة بمحتوى المقرر."],
  ["menu_book", "محتوى دراسي منظم", "مذكرات وفيديوهات وملفات لكل مادة."],
  ["quiz", "امتحانات ومتابعة", "مسودات قابلة للمراجعة ومتابعة التقدم."],
  ["groups", "بوابات حسب الدور", "مساحة واضحة للإدارة والمدرس والطالب."],
];

export function LandingPage() {
  useEffect(() => {
    const root = document.querySelector(".public-site");
    if (!root || window.matchMedia("(prefers-reduced-motion: reduce)").matches || !("IntersectionObserver" in window)) return;
    const targets = root.querySelectorAll(".public-section-heading, .public-feature, .role-chips span, .public-ai, .public-footer");
    root.classList.add("reveal-ready");
    const observer = new IntersectionObserver((entries) => {
      entries.forEach((entry) => {
        if (entry.isIntersecting) {
          entry.target.classList.add("is-visible");
          observer.unobserve(entry.target);
        }
      });
    }, { threshold: 0.12, rootMargin: "0px 0px -24px 0px" });
    targets.forEach((target, index) => {
      (target as HTMLElement).style.setProperty("--reveal-delay", `${Math.min(index % 4, 3) * 70}ms`);
      target.classList.add("public-reveal");
      observer.observe(target);
    });
    return () => { observer.disconnect(); root.classList.remove("reveal-ready"); };
  }, []);

  return <div className="public-site" dir="rtl">
    <header className="public-header">
      <Link to="/" className="public-brand"><EduCoreLogoMark /><span><b>EduCore</b><small>التعليم أوضح</small></span></Link>
      <nav><a href="#features">المميزات</a><a href="#roles">بوابات EduCore</a><a href="#about">عن المنصة</a></nav>
      <div className="public-header-actions"><Link to="/signup" className="button secondary">إنشاء حساب</Link><Link to="/login" className="button primary">تسجيل الدخول <span className="ms" aria-hidden="true">arrow_back</span></Link></div>
    </header>
    <main>
      <section className="public-hero">
        <span className="hero-halo hero-halo-one" aria-hidden="true" /><span className="hero-halo hero-halo-two" aria-hidden="true" />
        <div className="public-copy"><span className="eyebrow light hero-kicker"><i /> منصة تعليمية من VOLTIQ</span><h1>كل أدوات التعليم،<br /><span>في مكان واحد.</span></h1><p>نظّم الدراسة، تابع التقدم، وخلي الذكاء الاصطناعي قريب من محتوى المقرر. مساحة واحدة للمدرس والطالب وإدارة المركز.</p><div className="public-actions"><Link to="/signup" className="button white">ابدأ مع EduCore <span className="ms" aria-hidden="true">arrow_back</span></Link><Link to="/login" className="button outline-light">تسجيل الدخول</Link></div><div className="hero-proof"><span><i className="ms">auto_awesome</i> مساعد ذكي للمذاكرة</span><span><i className="ms">hub</i> متصلة بكل أدوار التعليم</span></div></div>
        <div className="public-preview"><div className="preview-window"><div className="preview-top"><span /><span /><span /><b>مساحة الطالب</b></div><div className="preview-welcome"><small>أهلًا يا يوسف</small><b>خلّي مذاكرتك أوضح</b><span>مساعد المذاكرة جاهز لمساعدتك.</span></div><div className="preview-cards"><div><span className="ms">menu_book</span><small>مقرراتي</small><b>٣ مواد</b></div><div><span className="ms">quiz</span><small>اختبارات قادمة</small><b>٢ هذا الأسبوع</b></div></div><div className="preview-chat"><span className="ms">auto_awesome</span><div><b>مساعد المذاكرة</b><small>اسأل عن درس من المذكرة...</small></div><span className="chat-pulse" /></div></div><div className="preview-float preview-float-top"><span className="ms">auto_awesome</span><span><b>EduCore AI</b><small>جاهز يساعدك</small></span><i /></div><div className="preview-float preview-float-bottom"><span className="ms">task_alt</span><span><b>تقدمك واضح</b><small>خطوة جديدة كل يوم</small></span></div></div>
      </section>
      <section className="public-section" id="features"><div className="public-section-heading"><span className="eyebrow">مصممة للتعلّم</span><h2>كل ما يحتاجه يومك الدراسي</h2><p>أدوات مترابطة تساعد كل شخص يركز على دوره.</p></div><div className="public-feature-grid">{features.map(([icon, title, text]) => <article className="public-feature" key={title}><span className="feature-icon ms" aria-hidden="true">{icon}</span><h3>{title}</h3><p>{text}</p></article>)}</div></section>
      <section className="public-roles" id="roles"><div className="public-section-heading"><span className="eyebrow light">مساحة تناسبك</span><h2>بوابة مستقلة لكل دور</h2><p>ابدأ من المساحة المناسبة لك داخل EduCore.</p></div><div className="role-chips"><span>إدارة السنتر</span><span>المدرس</span><span>الطالب</span><span>السكرتارية</span><span>المعلم المستقل</span></div></section>
      <section className="public-ai" id="about"><span className="ai-banner-icon ms" aria-hidden="true">auto_awesome</span><div><span className="eyebrow">EduCore AI</span><h2>مساعدة ذكية من محتوى المقرر</h2><p>شرح ومراجعة واختبارات مبنية على المواد الدراسية، مع تلميحات تشجع الطالب على التفكير.</p></div><Link className="button primary" to="/login">استكشف بوابة الطالب <span className="ms" aria-hidden="true">arrow_back</span></Link></section>
    </main>
    <footer className="public-footer"><Link to="/" className="public-brand"><EduCoreLogoMark /><span><b>EduCore</b><small>من VOLTIQ</small></span></Link><span>مساحة تساعد على تعليم أفضل.</span><Link to="/login">تسجيل الدخول</Link></footer>
  </div>;
}
