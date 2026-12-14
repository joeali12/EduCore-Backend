import { useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import { useAuth } from "../contexts/AuthContext";
import { StatCard } from "../components/StatCard";
import { academicService, examsService, learningService, reportsService } from "../services";
import type { DashboardReport, ExamRecord } from "../services/api-types";

function Pie({ slices, label }: { slices: { value: number; color: string; name: string }[]; label: string }) {
  const total = slices.reduce((sum, slice) => sum + Math.max(0, slice.value), 0) || 1;
  let cursor = 0;
  const gradient = slices.map((slice) => {
    const start = cursor;
    cursor += (Math.max(0, slice.value) / total) * 360;
    return `${slice.color} ${start}deg ${cursor}deg`;
  }).join(", ");
  return <div className="chart-card">
    <div className="pie" style={{ background: `conic-gradient(${gradient})` }} aria-hidden="true" />
    <div><b>{label}</b>{slices.map((slice) => <p className="muted" key={slice.name}>{slice.name}: {slice.value}</p>)}</div>
  </div>;
}

export function DashboardPage() {
  const { user } = useAuth();
  const [report, setReport] = useState<DashboardReport | null>(null);
  const [jobs, setJobs] = useState(0);
  const [examRows, setExamRows] = useState<ExamRecord[]>([]);
  const [exams, setExams] = useState(0);
  const [groups, setGroups] = useState(0);
  const [students, setStudents] = useState(0);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;
    Promise.allSettled([
      reportsService.dashboard(),
      academicService.groups(undefined, 50),
      academicService.students(undefined, 50),
      examsService.list(undefined, 20),
      learningService.aiJobs(undefined, 20),
    ]).then((results) => {
      if (!active) return;
      if (results[0].status === "fulfilled") setReport(results[0].value);
      if (results[1].status === "fulfilled") setGroups(results[1].value.items.length);
      if (results[2].status === "fulfilled") setStudents(results[2].value.items.length);
      if (results[3].status === "fulfilled") {
        setExamRows(results[3].value.items);
        setExams(results[3].value.items.length);
      }
      if (results[4].status === "fulfilled") setJobs(results[4].value.items.length);
      const failed = results.find((item) => item.status === "rejected");
      if (failed && failed.status === "rejected") setError(failed.reason instanceof Error ? failed.reason.message : "");
    });
    return () => { active = false; };
  }, []);

  const passed = useMemo(() => examRows.filter((item) => /pass|complet|approved/i.test(item.status)).length, [examRows]);
  const failed = useMemo(() => examRows.filter((item) => /fail|reject/i.test(item.status)).length, [examRows]);
  const pendingExams = Math.max(0, exams - passed - failed);
  const collected = Number(report?.collectedThisMonth ?? 0);
  const outstanding = Number(report?.outstandingTotal ?? 0);

  if (!user) return null;
  const student = user.role === "student";
  const teacher = user.role === "teacher" || user.role === "solo";
  const independentTeacher = user.role === "solo";
  const subject = user.subject?.trim() || (student ? "مادتك" : "عام");
  const secretary = user.role === "secretary";
  const title = student ? `أهلًا يا ${user.name}` : `صباح الخير يا ${user.name}`;
  const description = student
    ? "مساحتك مربوطة بالباك. ارفع مذكرة وابدأ مراجعة."
    : secretary
      ? "تحصيل حقيقي من الفواتير والمدفوعات."
      : independentTeacher
        ? `مساحة ${user.tenantName || subject} مربوطة بالـ API.`
        : teacher
          ? "المجموعات والطلاب والـ AI من الباك مباشرة."
          : `مساحة ${user.tenantName || "السنتر"} — أرقام حية من التقارير.`;
  const stats: [string, string, string, string][] = student
    ? [["مجموعاتي", String(report?.activeGroups ?? groups), "من الباك", "groups"], ["امتحانات", String(exams), "مسجلة", "quiz"], ["جوبز AI", String(jobs), "توليد ومراجعة", "smart_toy"], ["مستحقات", String(report?.outstandingTotal ?? 0), "ج.م", "payments"]]
    : teacher
      ? [["مجموعاتي", String(report?.activeGroups ?? groups), subject, "groups"], ["طلابي", String(report?.activeStudents ?? students), "مسجّلين", "school"], ["امتحانات", String(exams), "على الباك", "quiz"], ["جوبز AI", String(report?.aiJobsThisMonth ?? jobs), "هذا الشهر", "auto_awesome"]]
      : secretary
        ? [["تحصيل الشهر", String(report?.collectedThisMonth ?? 0), "ج.م", "payments"], ["معلق", String(report?.outstandingTotal ?? 0), "ج.م", "pending_actions"], ["متأخر", String(report?.overdueInvoices ?? 0), "فاتورة", "groups"], ["جلسات اليوم", String(report?.sessionsToday ?? 0), "حصة", "event"]]
        : [["الطلاب", String(report?.activeStudents ?? students), "نشط", "school"], ["المجموعات", String(report?.activeGroups ?? groups), "مجموعة", "groups"], ["تحصيل الشهر", String(report?.collectedThisMonth ?? 0), "ج.م", "payments"], ["جوبز AI", String(report?.aiJobsThisMonth ?? jobs), "هذا الشهر", "auto_awesome"]];

  return <div className="dashboard-page">
    <section className="welcome-banner"><span className="eyebrow light">{user.tenantName || user.roleLabel}</span><h1>{title}</h1><p>{description}</p><div className="welcome-actions"><Link className="button white" to={student ? "/app/ai" : secretary ? "/app/collection" : "/app/groups"}>{student ? "افتح مساعد المذاكرة" : secretary ? "سجّلي عملية تحصيل" : "استعرض المجموعات"}<span className="ms" aria-hidden="true">arrow_back</span></Link>{(teacher || user.role === "admin") && <Link className="button outline-light" to="/app/ai">مساعد الـ AI</Link>}</div><span className="banner-orb orb-one" /><span className="banner-orb orb-two" /></section>
    {error && <div className="inline-notice" role="status">{error}</div>}
    <div className="stats-grid">{stats.map(([label, value, detail, icon]) => <StatCard key={label} label={label} value={value} detail={detail} icon={icon} />)}</div>
    <div className="charts-grid">
      <Pie label="تحصيل الشهر مقابل المستحق" slices={[
        { name: "محصّل", value: collected, color: "#4d57d0" },
        { name: "مستحق", value: outstanding, color: "#f2bd58" },
      ]} />
      <Pie label="الامتحانات: نجاح / سقوط / قيد" slices={[
        { name: "نجاح", value: passed, color: "#16a34a" },
        { name: "سقوط", value: failed, color: "#dc2626" },
        { name: "قيد المراجعة", value: pendingExams, color: "#94a3b8" },
      ]} />
      <Pie label="الطلاب مقابل المجموعات" slices={[
        { name: "طلاب", value: Number(report?.activeStudents ?? students), color: "#6366f1" },
        { name: "مجموعات", value: Number(report?.activeGroups ?? groups), color: "#22c55e" },
      ]} />
    </div>
    <div className="dashboard-columns">
      <section className="card"><div className="section-heading"><div><h2>ابدأ من هنا</h2><p className="muted">كل الأرقام فوق من الـ API مش من بيانات تجريبية</p></div></div>
        <div className="list-row"><span className="list-avatar">1</span><div className="row-copy"><b>مجموعة</b><span className="muted">{groups ? `${groups} مجموعة جاهزة` : "لسه مفيش — ضيف مجموعة"}</span></div></div>
        <div className="list-row"><span className="list-avatar">2</span><div className="row-copy"><b>محتوى</b><span className="muted">ارفع المذكرات؛ المساعد والامتحان بيستخدموها تلقائي</span></div></div>
        <div className="list-row"><span className="list-avatar">3</span><div className="row-copy"><b>AI</b><span className="muted">{jobs ? `${jobs} جوب` : "ولّد امتحان من المذكرات المرفوعة"}</span></div></div>
      </section>
      <section className="card focus-card"><div className="focus-icon ms" aria-hidden="true">auto_awesome</div><h2>EduCore AI متصل</h2><p>المساعد بيستخدم مذكرات مجموعتك وبيانات الحساب تلقائي.</p><Link className="button primary" to="/app/ai">افتح المساعد<span className="ms" aria-hidden="true">arrow_back</span></Link></section>
    </div>
  </div>;
}
