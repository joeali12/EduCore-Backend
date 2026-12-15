import { useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import { useAuth } from "../contexts/AuthContext";
import { StatCard } from "../components/StatCard";
import { academicService, examsService, financeService, learningService, reportsService } from "../services";
import type { DashboardReport, ExamRecord, GroupRecord, Invoice, StudentRecord } from "../services/api-types";

function CollectionRing({ collected, outstanding }: { collected: number; outstanding: number }) {
  const total = collected + outstanding;
  const pct = total > 0 ? Math.round((collected / total) * 100) : 100;
  const radius = 44;
  const circumference = 2 * Math.PI * radius;
  const offset = circumference - (pct / 100) * circumference;

  return (
    <article className="card dash-panel">
      <div className="dash-panel-head">
        <div>
          <h2>موقف التحصيل الشهري</h2>
          <p className="muted">نسبة السداد من إجمالي المستحق</p>
        </div>
        <Link className="text-button" to="/app/collection">التحصيل <span className="ms" aria-hidden="true">arrow_back</span></Link>
      </div>
      <div className="donut-layout">
        <div className="donut-wrap" aria-label={`نسبة التحصيل ${pct}%`}>
          <svg viewBox="0 0 112 112" className="donut-svg">
            <circle cx="56" cy="56" r={radius} className="donut-track" />
            <circle
              cx="56"
              cy="56"
              r={radius}
              className="donut-fill"
              strokeDasharray={circumference}
              strokeDashoffset={offset}
            />
          </svg>
          <div className="donut-center">
            <b>{pct}%</b>
            <small>محصّل</small>
          </div>
        </div>
        <div className="donut-legend">
          <div className="legend-row">
            <span className="legend-dot collected" />
            <div><small>المحصّل هذا الشهر</small><b>{collected.toLocaleString("ar-EG")} ج.م</b></div>
          </div>
          <div className="legend-row">
            <span className="legend-dot pending" />
            <div><small>المتبقي قيد التحصيل</small><b>{outstanding.toLocaleString("ar-EG")} ج.م</b></div>
          </div>
        </div>
      </div>
    </article>
  );
}

function GroupOccupancyPanel({ groups }: { groups: GroupRecord[] }) {
  const topGroups = groups.slice(0, 5);
  return (
    <article className="card dash-panel">
      <div className="dash-panel-head">
        <div>
          <h2>المجموعات ونسب الإشغال</h2>
          <p className="muted">{groups.length ? `${groups.length} مجموعة نشطة` : "لم تُنشأ مجموعات بعد"}</p>
        </div>
        <Link className="text-button" to="/app/groups">إدارة المجموعات <span className="ms" aria-hidden="true">arrow_back</span></Link>
      </div>
      {topGroups.length === 0 ? (
        <div className="dash-empty">أضف أول مجموعة لتنظيم الطلاب والمذكرات والامتحانات.</div>
      ) : (
        <div className="occupancy-list">
          {topGroups.map((g) => {
            const cap = g.capacity || Math.max(g.activeEnrollments, 20);
            const pct = Math.min(100, Math.round((g.activeEnrollments / cap) * 100));
            return (
              <div className="occupancy-row" key={g.id}>
                <div className="occupancy-meta">
                  <b>{g.name}</b>
                  <span>{g.activeEnrollments}{g.capacity ? ` / ${g.capacity}` : ""} طالب · {g.monthlyFee} ج.م</span>
                </div>
                <div className="occupancy-track">
                  <div className="occupancy-fill" style={{ width: `${Math.max(pct, g.activeEnrollments ? 8 : 0)}%` }} />
                </div>
              </div>
            );
          })}
        </div>
      )}
    </article>
  );
}

export function DashboardPage() {
  const { user } = useAuth();
  const [report, setReport] = useState<DashboardReport | null>(null);
  const [groupRows, setGroupRows] = useState<GroupRecord[]>([]);
  const [studentRows, setStudentRows] = useState<StudentRecord[]>([]);
  const [examRows, setExamRows] = useState<ExamRecord[]>([]);
  const [invoices, setInvoices] = useState<Invoice[]>([]);
  const [aiOnline, setAiOnline] = useState<{ available: boolean; model: string | null } | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!user) return;
    let active = true;
    const canReport = user.role === "admin" || user.role === "solo" || user.role === "secretary" || user.permissions?.includes("reports.read");
    const canFinance = user.role === "admin" || user.role === "solo" || user.role === "secretary" || user.permissions?.includes("finance.read");
    const canAiStatus = user.role === "admin" || user.role === "solo" || user.role === "student";

    Promise.allSettled([
      canReport ? reportsService.dashboard() : Promise.resolve(null),
      academicService.groups(undefined, 50),
      academicService.students(undefined, 50),
      examsService.list(undefined, 20),
      canFinance ? financeService.invoices(undefined, 50) : Promise.resolve({ items: [] as Invoice[], nextCursor: null }),
      canAiStatus ? learningService.aiStatus() : Promise.resolve(null),
    ]).then((results) => {
      if (!active) return;
      if (results[0].status === "fulfilled" && results[0].value) setReport(results[0].value);
      if (results[1].status === "fulfilled") setGroupRows(results[1].value.items);
      if (results[2].status === "fulfilled") setStudentRows(results[2].value.items);
      if (results[3].status === "fulfilled") setExamRows(results[3].value.items);
      if (results[4].status === "fulfilled") setInvoices(results[4].value.items);
      if (results[5].status === "fulfilled" && results[5].value) setAiOnline(results[5].value);
      const failed = results.find((item) => item.status === "rejected");
      if (failed && failed.status === "rejected") setError(failed.reason instanceof Error ? failed.reason.message : "");
    });
    return () => { active = false; };
  }, [user]);

  const hour = new Date().getHours();
  const greetingPrefix = hour < 12 ? "صباح الخير" : "مساء الخير";
  const collected = Number(report?.collectedThisMonth ?? 0);
  const outstanding = Number(report?.outstandingTotal ?? 0);
  const publishedExams = useMemo(() => examRows.filter((e) => /approv|publish/i.test(e.status)), [examRows]);
  const dueInvoices = useMemo(() => invoices.filter((i) => i.balance > 0).slice(0, 4), [invoices]);

  if (!user) return null;
  const student = user.role === "student";
  const teacher = user.role === "teacher" || user.role === "solo";
  const secretary = user.role === "secretary";
  const admin = user.role === "admin";
  const subject = user.subject?.trim() || "عام";

  const headline = student ? `أهلًا يا ${user.name}` : `${greetingPrefix} يا ${user.name}`;
  const subtitle = student
    ? "تابع محاضراتك ومذكراتك وامتحاناتك المتاحة أول بأول."
    : secretary
      ? "متابعة التسجيل، التحصيل الفوري، ويومية المركز."
      : teacher
        ? "إدارة طلابك ومجموعاتك والامتحانات الذكية في مكان واحد."
        : `لوحة القيادة التنفيذية لـ ${user.tenantName || "المركز"} — متابعة شاملة للطلاب والمدرسين والتحصيل.`;

  const stats: [string, string, string, string][] = student
    ? [
        ["مجموعاتي", String(report?.activeGroups ?? groupRows.length), "مجموعات نشطة", "groups"],
        ["امتحانات متاحة", String(publishedExams.length), "جاهزة للحل", "quiz"],
        ["إجمالي الامتحانات", String(examRows.length), "مسجلة بمجموعاتك", "fact_check"],
        ["مستحقات", `${outstanding.toLocaleString("ar-EG")} ج.م`, "الرصيد الحالي", "payments"],
      ]
    : secretary
      ? [
          ["تحصيل الشهر", `${collected.toLocaleString("ar-EG")} ج.م`, "إجمالي السداد", "payments"],
          ["المتبقي", `${outstanding.toLocaleString("ar-EG")} ج.م`, `${dueInvoices.length} فواتير مفتوحة`, "pending_actions"],
          ["الطلاب النشطون", String(report?.activeStudents ?? studentRows.length), "مسجلين بالسنتر", "school"],
          ["حصص اليوم", String(report?.sessionsToday ?? 0), "جلسات مجدولة", "event"],
        ]
      : teacher
        ? [
            ["مجموعاتي", String(report?.activeGroups ?? groupRows.length), subject, "groups"],
            ["طلابي", String(report?.activeStudents ?? studentRows.length), "طالب نشط", "school"],
            ["الامتحانات", String(examRows.length), `${publishedExams.length} منشور`, "quiz"],
            user.role === "solo"
              ? ["المساعد الذكي", aiOnline?.available ? "متصل" : "قيد الفحص", "Volt IQ", "auto_awesome"]
              : ["مقاعد محجوزة", String(groupRows.reduce((s, g) => s + g.activeEnrollments, 0)), "إجمالي المجموعات", "how_to_reg"],
          ]
        : [
            ["الطلاب النشطون", String(report?.activeStudents ?? studentRows.length), "مسجلين بالمركز", "school"],
            ["المجموعات", String(report?.activeGroups ?? groupRows.length), "مجموعة نشطة", "groups"],
            ["تحصيل الشهر", `${collected.toLocaleString("ar-EG")} ج.م`, `متبقي ${outstanding.toLocaleString("ar-EG")} ج.م`, "payments"],
            ["الامتحانات", String(examRows.length), `${publishedExams.length} منشور للطلاب`, "quiz"],
          ];

  return (
    <div className="dashboard-page">
      <section className="exec-hero">
        <div className="exec-hero-copy">
          <div className="exec-eyebrow-row">
            <span className="exec-pill">{user.tenantName || user.roleLabel}</span>
            {user.role !== "secretary" && user.role !== "teacher" && (
              <span className={"exec-ai-badge " + (aiOnline?.available ? "is-up" : "")}>
                <span className="dot" /> {aiOnline?.available ? "Volt IQ متصل معاك" : "جاري فحص حالة Volt IQ"}
              </span>
            )}
          </div>
          <h1>{headline}</h1>
          <p>{subtitle}</p>
          <div className="welcome-actions">
            {admin && (
              <>
                <Link className="button white" to="/app/teachers">إشراف المدرسين <span className="ms" aria-hidden="true">arrow_back</span></Link>
                <Link className="button outline-light" to="/app/staff">السكرتيرة والصلاحيات</Link>
                <Link className="button outline-light" to="/app/collection">التحصيل</Link>
                <Link className="button outline-light" to="/app/exams">مصمم الامتحانات</Link>
              </>
            )}
            {teacher && (
              <>
                <Link className="button white" to="/app/exams">تصميم امتحان ذكي <span className="ms" aria-hidden="true">arrow_back</span></Link>
                <Link className="button outline-light" to="/app/groups">المجموعات والحضور</Link>
                <Link className="button outline-light" to="/app/students">الطلاب</Link>
              </>
            )}
            {secretary && (
              <>
                <Link className="button white" to="/app/collection">التحصيل <span className="ms" aria-hidden="true">arrow_back</span></Link>
                <Link className="button outline-light" to="/app/students">تسجيل ونقل الطلاب</Link>
                <Link className="button outline-light" to="/app/journal">يومية النهاردة</Link>
              </>
            )}
            {student && (
              <>
                <Link className="button white" to="/app/exams">الامتحانات المتاحة <span className="ms" aria-hidden="true">arrow_back</span></Link>
                <button type="button" className="button outline-light" onClick={() => window.dispatchEvent(new Event("voltiq:open"))}>اسأل Volt IQ</button>
                <Link className="button outline-light" to="/app/notes">المذكرات</Link>
              </>
            )}
          </div>
        </div>
      </section>

      {error && <div className="inline-notice" role="status">{error}</div>}

      <div className="stats-grid">
        {stats.map(([label, value, detail, icon]) => (
          <StatCard key={label} label={label} value={value} detail={detail} icon={icon} />
        ))}
      </div>

      {!student && (
        <div className="dash-analytics-grid">
          {(admin || secretary || user.role === "solo") ? (
            <CollectionRing collected={collected} outstanding={outstanding} />
          ) : (
            <article className="card dash-panel">
              <div className="dash-panel-head">
                <div><h2>بنك الامتحانات الذكي</h2><p className="muted">جهّز امتحانات بمستويات صعوبة مختلفة</p></div>
                <Link className="text-button" to="/app/exams">افتح الامتحانات <span className="ms" aria-hidden="true">arrow_back</span></Link>
              </div>
              <div className="ai-quick-card">
                <p>اختَر المجموعة، وزّع الأسئلة بين السهل والمتوسط والصعب، وصدّرها Word أو PDF جامعي على عدد الطلاب أو انشرها فورًا.</p>
                <Link className="button primary" to="/app/exams">إنشاء امتحان جديد</Link>
              </div>
            </article>
          )}
          <GroupOccupancyPanel groups={groupRows} />
        </div>
      )}

      <div className="dashboard-columns">
        <section className="card">
          <div className="section-heading">
            <div>
              <h2>{student ? "الامتحانات المتاحة لك" : "آخر الامتحانات المسجلة"}</h2>
              <p className="muted">{examRows.length ? `${examRows.length} امتحان` : "لا توجد امتحانات بعد"}</p>
            </div>
            <Link className="text-button" to="/app/exams">عرض الكل <span className="ms" aria-hidden="true">arrow_back</span></Link>
          </div>
          {examRows.length > 0 ? (
            examRows.slice(0, 4).map((exam) => (
              <div className="list-row" key={exam.id}>
                <span className="list-avatar ms" aria-hidden="true">quiz</span>
                <div className="row-copy">
                  <b>{exam.title}</b>
                  <span className="muted">{exam.questions.length} سؤال · {exam.totalMarks} درجة</span>
                </div>
                <span className={"status " + (/approv|publish/i.test(exam.status) ? "status-ok" : "status-warn")}>
                  {/approv|publish/i.test(exam.status) ? "منشور" : "مسودة"}
                </span>
              </div>
            ))
          ) : (
            <div className="dash-empty">لا توجد امتحانات مسجلة حاليًا.</div>
          )}
        </section>

        {student ? (
          <section className="card focus-card">
            <div className="focus-icon ms" aria-hidden="true">auto_awesome</div>
            <h2>Volt IQ جاهز للمذاكرة</h2>
            <p>اسأل عن أي جزئية في مذكرات مجموعتك، أو اطلب تلميحات وأسئلة مراجعة سريعة من الزر العائم أسفل الشاشة.</p>
            <button type="button" className="button primary" onClick={() => window.dispatchEvent(new Event("voltiq:open"))}>افتح Volt IQ <span className="ms" aria-hidden="true">arrow_back</span></button>
          </section>
        ) : user.role === "teacher" ? (
          <section className="card focus-card">
            <div className="focus-icon ms" aria-hidden="true">campaign</div>
            <h2>متابعة المجموعات والحصص</h2>
            <p>افتح صفحة أي مجموعة لمتابعة حضور الطلاب، رفع المذكرات والفيديوهات، أو تصحيح الامتحانات.</p>
            <Link className="button primary" to="/app/groups">فتح المجموعات <span className="ms" aria-hidden="true">arrow_back</span></Link>
          </section>
        ) : (
          <section className="card">
            <div className="section-heading">
              <div>
                <h2>متابعة التحصيل والفواتير</h2>
                <p className="muted">{dueInvoices.length ? `${dueInvoices.length} فواتير بها رصيد` : "كل الفواتير مسددة"}</p>
              </div>
              <Link className="text-button" to={secretary ? "/app/collection" : "/app/journal"}>التفاصيل <span className="ms" aria-hidden="true">arrow_back</span></Link>
            </div>
            {dueInvoices.length > 0 ? (
              dueInvoices.map((inv) => (
                <div className="list-row" key={inv.id}>
                  <span className="list-avatar ms" aria-hidden="true">receipt</span>
                  <div className="row-copy">
                    <b>{inv.studentName || "طالب"}</b>
                    <span className="muted">فاتورة {inv.number}</span>
                  </div>
                  <b>{inv.balance} ج.م</b>
                </div>
              ))
            ) : (
              <div className="dash-empty">لا توجد مستحقات معلقة حاليًا.</div>
            )}
          </section>
        )}
      </div>
    </div>
  );
}
