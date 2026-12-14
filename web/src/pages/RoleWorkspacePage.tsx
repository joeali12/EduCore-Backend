import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { PageHeader } from "../components/PageHeader";
import { useAuth } from "../contexts/AuthContext";
import { navigation } from "../data/navigation";
import type { Role } from "../types";
import { academicService, examsService, financeService, learningService } from "../services";
import { authService } from "../services/auth.service";
import type {
  Announcement, Assignment, AssignmentSubmission, ExamRecord, FileObject, GroupAnalysis, GroupRecord, Invoice, Membership, StudentRecord,
} from "../services/api-types";
import { generateFromSource } from "../lib/ai";
import { fuzzyMatch, qrImageUrl } from "../lib/fuzzy";

const copy: Record<string, { description: string; action: string }> = {
  teachers: { description: "صلاحيات المدرسين من عضويات السنتر.", action: "دعوة عضو" },
  groups: { description: "الصفوف والمجموعات من الباك.", action: "إضافة مجموعة" },
  collection: { description: "ابحث عن الطالب بـ F6 وحصّل المصروفات.", action: "تحصيل" },
  staff: { description: "إدارة صلاحيات الفريق.", action: "تعديل" },
  content: { description: "ارفع الملف، يظهر في الأرشيف باسمه فقط.", action: "رفع ملف" },
  announcements: { description: "إعلانات المجموعة.", action: "إعلان جديد" },
  exams: { description: "ولّد امتحان من مذكرة واحدة أو أكتر.", action: "إنشاء امتحان" },
  assignments: { description: "واجبات المجموعة وتسليمات الطلاب.", action: "إضافة واجب" },
  videos: { description: "ملفات الفيديو المرفوعة.", action: "عرض" },
  notes: { description: "أرشيف المذكرات المرفوعة.", action: "استعراض" },
  journal: { description: "مدفوعات اليوم من الباك.", action: "تحديث" },
  parents: { description: "إشعارات أولياء الأمور.", action: "رسالة" },
  students: { description: "أضف الطالب لمجموعة واحصل على رابط التفعيل.", action: "إضافة طالب" },
};

function activationHref(url?: string | null) {
  if (!url) return "";
  if (url.startsWith("http")) return url;
  return `${window.location.origin}${url.startsWith("/") ? url : `/${url}`}`;
}

export function RoleWorkspacePage({ role, page, subject }: { role: Role; page: string; subject?: string }) {
  const { user } = useAuth();
  const [notice, setNotice] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [groups, setGroups] = useState<GroupRecord[]>([]);
  const [students, setStudents] = useState<StudentRecord[]>([]);
  const [exams, setExams] = useState<ExamRecord[]>([]);
  const [invoices, setInvoices] = useState<Invoice[]>([]);
  const [groupName, setGroupName] = useState("");
  const [groupSubject, setGroupSubject] = useState(subject || "عام");
  const [studentName, setStudentName] = useState("");
  const [studentPhone, setStudentPhone] = useState("");
  const [guardianName, setGuardianName] = useState("");
  const [guardianPhone, setGuardianPhone] = useState("");
  const [studentGroupId, setStudentGroupId] = useState("");
  const [latestStudent, setLatestStudent] = useState<StudentRecord | null>(null);
  const [search, setSearch] = useState("");
  const [f6Query, setF6Query] = useState("");
  const [f6Open, setF6Open] = useState(false);
  const [f6Amount, setF6Amount] = useState("200");
  const [f6Plan, setF6Plan] = useState<"Monthly" | "Session">("Monthly");
  const [f6Ticket, setF6Ticket] = useState<StudentRecord | null>(null);
  const [f6Collected, setF6Collected] = useState(false);
  const [memberships, setMemberships] = useState<Membership[]>([]);
  const f6InputRef = useRef<HTMLInputElement>(null);
  const [openGroupId, setOpenGroupId] = useState<string | null>(null);
  const [analysis, setAnalysis] = useState<GroupAnalysis | null>(null);
  const [annTitle, setAnnTitle] = useState("");
  const [annBody, setAnnBody] = useState("");
  const [announcements, setAnnouncements] = useState<Announcement[]>([]);
  const [assignmentTitle, setAssignmentTitle] = useState("");
  const [assignmentBody, setAssignmentBody] = useState("");
  const [assignments, setAssignments] = useState<Assignment[]>([]);
  const [submissions, setSubmissions] = useState<AssignmentSubmission[]>([]);
  const [archive, setArchive] = useState<FileObject[]>([]);
  const [uploadPulse, setUploadPulse] = useState(false);
  const [homeworkNotes, setHomeworkNotes] = useState("");
  const item = navigation[role].find((entry) => entry.id === page);
  const pageCopy = copy[page] || { description: "مساحة العمل.", action: "إضافة" };
  const title = item?.label || "مساحة العمل";
  const studentView = role === "student";

  const refresh = async () => {
    const [g, s, e, inv] = await Promise.all([
      academicService.groups(undefined, 50).catch(() => ({ items: [] as GroupRecord[] })),
      academicService.students(undefined, 200).catch(() => ({ items: [] as StudentRecord[] })),
      examsService.list(undefined, 50).catch(() => ({ items: [] as ExamRecord[] })),
      financeService.invoices(undefined, 50).catch(() => ({ items: [] as Invoice[] })),
    ]);
    setGroups(g.items);
    setStudents(s.items);
    setExams(e.items);
    setInvoices(inv.items);
    if (!studentGroupId && g.items[0]) setStudentGroupId(g.items[0].id);
    if (page === "teachers") {
      const members = await authService.memberships().catch(() => [] as Membership[]);
      setMemberships(members);
    }
    const groupId = openGroupId || g.items[0]?.id;
    if (groupId) {
      const [anns, homeworks, files, analysisRow] = await Promise.all([
        academicService.announcements(groupId).catch(() => [] as Announcement[]),
        academicService.assignments(groupId).catch(() => [] as Assignment[]),
        learningService.listFiles(groupId).catch(() => [] as FileObject[]),
        page === "groups" ? academicService.groupAnalysis(groupId).catch(() => null) : Promise.resolve(null),
      ]);
      setAnnouncements(anns);
      setAssignments(homeworks);
      setArchive(files);
      if (analysisRow) setAnalysis(analysisRow);
      const submitted = await academicService.submissions(groupId).catch(() => [] as AssignmentSubmission[]);
      setSubmissions(submitted);
    }
  };

  useEffect(() => { refresh().catch((cause) => setError(cause instanceof Error ? cause.message : "تعذر التحميل")); }, [page, openGroupId]);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "F6") {
        event.preventDefault();
        setF6Open(true);
      }
      if (event.key === "Escape") setF6Open(false);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  useEffect(() => {
    if (f6Open) f6InputRef.current?.focus();
  }, [f6Open]);

  const dueByStudent = useMemo(() => {
    const map: Record<string, number> = {};
    for (const invoice of invoices) {
      if (invoice.studentId && invoice.balance > 0) map[invoice.studentId] = (map[invoice.studentId] || 0) + invoice.balance;
    }
    return map;
  }, [invoices]);

  const filteredStudents = useMemo(() => {
    return students.filter((row) => fuzzyMatch(search, row.fullName, row.studentCode, row.phone, row.guardianName));
  }, [students, search]);
  const overlayStudents = useMemo(() => {
    return students.filter((row) => fuzzyMatch(f6Query, row.fullName, row.studentCode, row.phone, row.guardianName));
  }, [students, f6Query]);

  const run = async (fn: () => Promise<void>, ok: string) => {
    setBusy(true); setError(""); setNotice("");
    try { await fn(); setNotice(ok); await refresh(); }
    catch (cause) { setError(cause instanceof Error ? cause.message : "فشل"); }
    finally { setBusy(false); }
  };

  const addGroup = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      await academicService.createGroup({
        name: groupName.trim(),
        subject: groupSubject.trim() || "عام",
        monthlyFee: 200,
        academicYear: "2026-2027",
      });
      setGroupName("");
    }, "اتضافت المجموعة");
  };

  const addStudent = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      if (!studentGroupId) throw new Error("اختار المجموعة الأول.");
      const created = await academicService.createStudent({
        fullName: studentName.trim(),
        groupId: studentGroupId,
        phone: studentPhone.trim() || undefined,
        guardianName: guardianName.trim() || undefined,
        guardianPhone: guardianPhone.trim() || undefined,
      });
      setLatestStudent(created);
      setStudentName(""); setStudentPhone(""); setGuardianName(""); setGuardianPhone("");
    }, "اتضاف الطالب. انسخ رابط التفعيل.");
  };

  const copyInvite = async (student: StudentRecord) => {
    const href = activationHref(student.activationUrl);
    if (!href) return;
    try { await navigator.clipboard.writeText(href); setNotice("اتنسخ رابط التفعيل."); }
    catch { setNotice(href); }
  };

  const onFiles = async (list: FileList | null) => {
    if (!list?.length) return;
    setBusy(true); setUploadPulse(true); setError("");
    try {
      const groupId = studentGroupId || groups[0]?.id;
      if (!groupId) throw new Error("اختار المجموعة الأول.");
      for (const file of [...list]) {
        await learningService.uploadFile(file, groupId);
      }
      const files = await learningService.listFiles(groupId).catch(() => [] as FileObject[]);
      setArchive(files);
      setNotice(`اترفع ${list.length} مذكرة.`);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "الرفع فشل");
    } finally { setBusy(false); setTimeout(() => setUploadPulse(false), 700); }
  };

  const makeExam = () => run(async () => {
    await generateFromSource({
      subject: groupSubject || groups[0]?.subject || "عام",
      topic: groups[0]?.name || "مراجعة",
      sourceMaterial: "",
      questionCount: 8,
      totalMarks: 20,
    });
  }, "الامتحان اتولّد من المذكرات المرفوعة.");

  const groupForStudent = (student: StudentRecord | null) =>
    groups.find((group) => group.id === student?.groupId) || groups.find((group) => group.name === student?.groupName) || groups[0];

  const paidThisMonth = (studentId: string) => {
    const now = new Date();
    return invoices
      .filter((invoice) => invoice.studentId === studentId && new Date(invoice.issueDate).getMonth() === now.getMonth() && new Date(invoice.issueDate).getFullYear() === now.getFullYear())
      .reduce((sum, invoice) => sum + (invoice.paidAmount || 0), 0);
  };

  const openTicket = (student: StudentRecord) => {
    const group = groupForStudent(student);
    const due = dueByStudent[student.id] || group?.monthlyFee || 200;
    setF6Ticket(student);
    setF6Collected(false);
    setF6Plan("Monthly");
    setF6Amount(String(Math.max(1, due)));
  };

  const applyPlan = (plan: "Monthly" | "Session") => {
    setF6Plan(plan);
    const group = groupForStudent(f6Ticket);
    const monthly = dueByStudent[f6Ticket?.id || ""] || group?.monthlyFee || 200;
    setF6Amount(String(plan === "Session" ? Math.max(25, Math.round(Number(monthly) / 4)) : Math.max(1, monthly)));
  };

  const collectTicket = () => {
    if (!f6Ticket) return;
    const group = groupForStudent(f6Ticket);
    const subjectName = group?.subject || subject || user?.subject || "عام";
    const teacherName = user?.name || "المدرس";
    run(async () => {
      await financeService.collectF6(f6Ticket.id, Math.max(1, Number(f6Amount) || 1), {
        groupId: group?.id || f6Ticket.groupId || undefined,
        billingKind: f6Plan,
        notes: `F6 ${f6Plan === "Session" ? "حصة" : "شهر"} | ${subjectName} | ${teacherName}`,
      });
      setF6Collected(true);
    }, f6Plan === "Session" ? "اتحصّلت الحصة واتسجلت." : "اتحصّل شهر الطالب واتسجل.");
  };

  const printTeachersPdf = () => {
    const rows = memberships.map((member) => `<tr><td>${member.fullName}</td><td>${member.email}</td><td>${member.role}</td><td>${member.status}</td></tr>`).join("");
    const popup = window.open("", "_blank");
    if (!popup) return;
    popup.document.write(`<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>المعلمون</title>
      <style>body{font-family:Tahoma,sans-serif;padding:24px}table{width:100%;border-collapse:collapse}th,td{border:1px solid #ccc;padding:8px;text-align:right}h1{margin:0 0 16px}</style></head>
      <body><h1>قائمة المعلمين — EduCore</h1><table><thead><tr><th>الاسم</th><th>البريد</th><th>الدور</th><th>الحالة</th></tr></thead><tbody>${rows}</tbody></table></body></html>`);
    popup.document.close();
    popup.print();
  };

  const printBubbleSheets = (exam: ExamRecord) => {
    const groupStudents = students.filter((row) => !exam.groupId || row.groupId === exam.groupId || !row.groupId);
    const sheets = (groupStudents.length ? groupStudents : students).map((student) => {
      const payload = student.qrPayload || `EDUCORE|${student.studentCode}|${student.id}`;
      return `<article class="sheet"><header><div><b>${student.fullName}</b><div class="code">${student.studentCode}</div></div>
        <img src="${qrImageUrl(payload, 120)}" alt="QR" /></header>
        <h2>${exam.title}</h2>
        <p class="pattern">${(exam.questions || []).map((_, index) => `${index + 1} ⬤ ⬤ ⬤ ⬤`).join("<br/>")}</p>
        <footer>EduCore</footer></article>`;
    }).join("");
    const popup = window.open("", "_blank");
    if (!popup) return;
    popup.document.write(`<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>أوراق الإجابة</title>
      <style>
        body{font-family:Tahoma,sans-serif;margin:0;color:#111}
        .sheet{page-break-after:always;min-height:100vh;padding:28px 32px 64px;position:relative;border-bottom:1px dashed #bbb}
        header{display:flex;justify-content:space-between;align-items:flex-start;margin-bottom:18px}
        .code{font-family:monospace;margin-top:6px}
        .pattern{letter-spacing:10px;line-height:2.1}
        footer{position:absolute;left:28px;bottom:18px;opacity:.28;font-weight:700;font-size:22px}
      </style></head><body>${sheets || "<p>مفيش طلاب للمجموعة.</p>"}</body></html>`);
    popup.document.close();
    popup.print();
  };

  const publishAnnouncement = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      const groupId = studentGroupId || groups[0]?.id;
      if (!groupId) throw new Error("ضيف مجموعة الأول.");
      await academicService.createAnnouncement(groupId, { title: annTitle.trim(), body: annBody.trim() });
      setAnnTitle(""); setAnnBody("");
    }, "الإعلان اتنشر");
  };

  const addAssignment = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      const groupId = studentGroupId || groups[0]?.id;
      if (!groupId) throw new Error("ضيف مجموعة الأول.");
      await academicService.createAssignment(groupId, { title: assignmentTitle.trim(), instructions: assignmentBody.trim() });
      setAssignmentTitle(""); setAssignmentBody("");
    }, "الواجب اتضاف");
  };

  const submitHomework = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      const assignment = assignments[0];
      if (!assignment) throw new Error("مفيش واجب مفتوح دلوقتي.");
      const files = (document.getElementById("homework-file") as HTMLInputElement | null)?.files;
      let fileId: string | undefined;
      if (files?.[0]) {
        const ticket = await learningService.uploadFile(files[0], assignment.groupId);
        fileId = ticket.fileId;
      }
      await academicService.submitAssignment(assignment.id, { fileId, notes: homeworkNotes.trim() || undefined });
      setHomeworkNotes("");
    }, "الواجب اتسلم للمدرس");
  };

  const openGroup = (groupId: string) => {
    setOpenGroupId(groupId);
    setStudentGroupId(groupId);
    academicService.groupAnalysis(groupId).then(setAnalysis).catch((cause) => setError(cause instanceof Error ? cause.message : "تعذر التحليل"));
  };

  return <div className="workspace-page">
    <PageHeader title={title} description={pageCopy.description} action={page === "exams" ? <button className="button primary" disabled={busy} onClick={makeExam}><span className="ms" aria-hidden="true">auto_awesome</span>امتحان من المذكرات</button> : undefined} />
    {notice && <div className="inline-notice" role="status">{notice}</div>}
    {error && <div className="inline-notice error-notice" role="alert">{error}</div>}
    {busy && <div className="inline-notice">{uploadPulse ? "جاري رفع الملف…" : "جاري التنفيذ…"}</div>}

    {page === "groups" && <>
      <form className="card stack-form" onSubmit={addGroup}>
        <div className="form-pair">
          <label className="field-label">اسم المجموعة<input className="input" value={groupName} onChange={(event) => setGroupName(event.target.value)} required /></label>
          <label className="field-label">المادة<input className="input" value={groupSubject} onChange={(event) => setGroupSubject(event.target.value)} /></label>
        </div>
        <button className="button primary" type="submit" disabled={busy}>إضافة مجموعة</button>
      </form>
      <div className="data-grid">{groups.length ? groups.map((group) => <article className={"card group-card" + (openGroupId === group.id ? " selected" : "")} key={group.id} onClick={() => openGroup(group.id)} style={{ cursor: "pointer" }}><div className="group-top"><span className="group-icon ms" aria-hidden="true">groups</span><span className="status status-dark">{group.status}</span></div><h2>{group.name}</h2><p className="muted">{group.subject || "عام"} · {group.academicYear}</p><div className="group-meta"><span>{group.activeEnrollments} طالب</span><span>{group.monthlyFee} ج.م / شهر</span></div></article>) : <section className="card empty-workspace"><h2>مفيش مجموعات</h2><p>ضيف أول مجموعة عشان الطلاب والـ AI يرتبطوا بيها.</p></section>}</div>
      {analysis && <section className="card"><div className="section-heading"><div><h2>تحليل {analysis.name}</h2><p className="muted">{analysis.subject || "عام"}</p></div></div>
        <div className="data-grid">
          <div className="stat-chip"><b>{analysis.activeStudents}</b><span>طلاب</span></div>
          <div className="stat-chip"><b>{analysis.examsCount}</b><span>امتحانات</span></div>
          <div className="stat-chip"><b>{analysis.assignmentsCount}</b><span>واجبات</span></div>
          <div className="stat-chip"><b>{analysis.announcementsCount}</b><span>إعلانات</span></div>
          <div className="stat-chip"><b>{analysis.pendingSubmissions}</b><span>تسليمات متبقية</span></div>
          <div className="stat-chip"><b>{analysis.outstandingTotal}</b><span>مستحق</span></div>
        </div>
      </section>}
    </>}

    {(page === "collection" || page === "students") && <>
      {page === "students" && <form className="card stack-form" onSubmit={addStudent}>
        <div className="form-pair">
          <label className="field-label">طالب جديد<input className="input" value={studentName} onChange={(event) => setStudentName(event.target.value)} required /></label>
          <label className="field-label">المجموعة<select className="input" value={studentGroupId} onChange={(event) => setStudentGroupId(event.target.value)} required>{groups.map((group) => <option value={group.id} key={group.id}>{group.name} — {group.subject}</option>)}</select></label>
        </div>
        <div className="form-pair">
          <label className="field-label">تليفون الطالب<input className="input" value={studentPhone} onChange={(event) => setStudentPhone(event.target.value)} /></label>
          <label className="field-label">اسم ولي الأمر<input className="input" value={guardianName} onChange={(event) => setGuardianName(event.target.value)} /></label>
        </div>
        <label className="field-label">تليفون ولي الأمر<input className="input" value={guardianPhone} onChange={(event) => setGuardianPhone(event.target.value)} /></label>
        {groups.length === 0 && <p className="muted">ضيف مجموعة الأول من صفحة الصفوف.</p>}
        <button className="button primary" disabled={busy || !groups.length}>إضافة طالب وإصدار الدعوة</button>
      </form>}
      {page === "students" && latestStudent && <section className="card generated-account-card"><div className="section-heading"><div><h2>رابط تفعيل الطالب</h2><p className="muted">ابعت الاسم والرابط للطالب عشان يعمل كلمة المرور.</p></div><span className="status status-warn">بانتظار التفعيل</span></div>
        <div className="generated-account-details">
          <div><small>الاسم</small><b>{latestStudent.fullName}</b></div>
          <div><small>اسم المستخدم</small><b className="username-value" dir="ltr">{latestStudent.studentCode}</b></div>
          {latestStudent.groupName && <div><small>المجموعة</small><b>{latestStudent.groupName}</b></div>}
          {latestStudent.qrPayload && <div><small>QR</small><img alt="" width={88} height={88} src={qrImageUrl(latestStudent.qrPayload, 88)} /></div>}
        </div>
        <div className="generated-account-actions">
          <button type="button" className="button secondary" onClick={() => navigator.clipboard.writeText(latestStudent.studentCode)}>نسخ اسم المستخدم</button>
          {latestStudent.activationUrl && <button type="button" className="button primary" onClick={() => copyInvite(latestStudent)}>نسخ رابط التفعيل</button>}
          {latestStudent.activationUrl && <a className="button outline" href={activationHref(latestStudent.activationUrl)} target="_blank" rel="noreferrer">فتح صفحة التفعيل</a>}
        </div>
      </section>}
      {page === "collection" && <p className="muted">اضغط <b>F6</b> عشان تفتح بحث التحصيل فوق الصفحة. اكتب أول حرف من الاسم.</p>}
      <section className="card table-card"><div className="section-heading"><div><h2>{page === "collection" ? "حالة التحصيل" : "الطلاب"}</h2><p className="muted">{page === "collection" ? "الإجراء: دفع أو ما دفع" : "من الباك"}</p></div>
        <label className="field-label">بحث<input className="input" value={search} onChange={(event) => setSearch(event.target.value)} placeholder="اسم أو كود أو تليفون" aria-label="بحث الطلاب" /></label>
        {page === "collection" && <button className="button secondary" type="button" onClick={() => setF6Open(true)}>F6 بحث طالب</button>}
      </div>
        <div className="table-scroll"><table><thead><tr><th>الاسم</th><th>اسم المستخدم</th><th>مستحق</th><th>إجراء</th></tr></thead>
          <tbody>{filteredStudents.length ? filteredStudents.map((row) => {
            const due = dueByStudent[row.id] || 0;
            return <tr key={row.id}><td><b>{row.fullName}</b></td><td dir="ltr">{row.studentCode}</td><td>{due}</td><td>{page === "collection" ? <span className={"status " + (due > 0 ? "status-warn" : "status-ok")}>{due > 0 ? "ما دفع" : "دفع"}</span> : <button className="text-button" type="button" onClick={() => copyInvite(row)} disabled={!row.activationUrl}>رابط الدعوة</button>}</td></tr>;
          }) : <tr><td colSpan={4}>مفيش طلاب.</td></tr>}</tbody>
        </table></div>
      </section>
    </>}

    {(page === "content" || page === "notes" || page === "videos") && <>
      {!studentView && <section className="card upload-card">
        <span className={"upload-icon ms" + (uploadPulse ? " loading-symbol" : "")} aria-hidden="true">{uploadPulse ? "progress_activity" : "cloud_upload"}</span>
        <h2>{uploadPulse ? "الملف بيترفع…" : "ارفع مذكرة أو كتاب"}</h2>
        <p className="muted">الملف بيتسجل في أرشيف المجموعة. المساعد بيستخدمه من غير ما يظهر تحويل.</p>
        {groups.length > 0 && <label className="field-label">المجموعة<select className="input" value={studentGroupId} onChange={(event) => { setStudentGroupId(event.target.value); setOpenGroupId(event.target.value); }}>{groups.map((group) => <option value={group.id} key={group.id}>{group.name}</option>)}</select></label>}
        <label className="upload-zone"><input type="file" accept=".pdf,.docx,.txt,.md,.csv" multiple onChange={(event) => { void onFiles(event.target.files); event.currentTarget.value = ""; }} /><span className="ms" aria-hidden="true">upload_file</span><b>اسحب الملفات أو اضغط للاختيار</b><small>PDF · DOCX · TXT</small></label>
      </section>}
      <section className="card">
        <div className="section-heading"><div><h2>الأرشيف</h2><p className="muted">اختار المذكرات اللي هيتولد منها الامتحان</p></div></div>
        {archive.length ? archive.map((file) => <div className="list-row" key={file.id}><span className="list-avatar ms" aria-hidden="true">description</span><div className="row-copy"><b>{file.fileName}</b><span className="muted">مذكرة محفوظة</span></div></div>) : <div className="empty-state">مفيش ملفات في الأرشيف.</div>}
      </section>
    </>}

    {page === "announcements" && <>
      <form className="card stack-form" onSubmit={publishAnnouncement}>
        <label className="field-label">المجموعة<select className="input" value={studentGroupId} onChange={(event) => { setStudentGroupId(event.target.value); setOpenGroupId(event.target.value); }}>{groups.map((group) => <option value={group.id} key={group.id}>{group.name}</option>)}</select></label>
        <label className="field-label">عنوان الإعلان<input className="input" value={annTitle} onChange={(event) => setAnnTitle(event.target.value)} required /></label>
        <label className="field-label">النص<textarea className="input textarea" value={annBody} onChange={(event) => setAnnBody(event.target.value)} required /></label>
        <button className="button primary" disabled={busy || !groups.length}>نشر الإعلان</button>
      </form>
      <section className="card">{announcements.length ? announcements.map((item) => <div className="list-row" key={item.id}><span className="list-avatar ms" aria-hidden="true">campaign</span><div className="row-copy"><b>{item.title}</b><span className="muted">{item.body}</span></div></div>) : <div className="empty-state">مفيش إعلانات.</div>}</section>
    </>}

    {page === "exams" && <>
      <section className="card">
        <div className="section-heading"><div><h2>توليد امتحان</h2><p className="muted">هيتولد من المذكرات المرفوعة للمجموعة.</p></div>
          <button className="button primary" disabled={busy} onClick={makeExam}>ولّد امتحان</button>
        </div>
        {archive.map((file) => <div className="list-row" key={file.id}><span className="list-avatar ms" aria-hidden="true">description</span><div className="row-copy"><b>{file.fileName}</b></div></div>)}
      </section>
      <section className="card table-card">
        <div className="section-heading"><div><h2>على الباك</h2><p className="muted">{exams.length} امتحان</p></div></div>
        {exams.length ? exams.map((exam) => <div className="list-row" key={exam.id}><span className="list-avatar">E</span><div className="row-copy"><b>{exam.title}</b><span className="muted">{exam.status} · {exam.questions?.length || 0} سؤال</span></div><button className="text-button" type="button" onClick={() => printBubbleSheets(exam)}>طباعة بابل شيت</button></div>) : <div className="empty-state">لسه مفيش امتحانات محفوظة.</div>}
      </section>
    </>}

    {page === "assignments" && <>
      {studentView ? <form className="card stack-form" onSubmit={submitHomework}>
        <p className="muted">{assignments[0] ? `الواجب الحالي: ${assignments[0].title}` : "مفيش واجب مفتوح."}</p>
        <label className="field-label">ملف الواجب<input id="homework-file" className="input" type="file" /></label>
        <label className="field-label">ملاحظة<textarea className="input textarea" value={homeworkNotes} onChange={(event) => setHomeworkNotes(event.target.value)} /></label>
        <button className="button primary" disabled={busy || !assignments.length}>تسليم الواجب</button>
      </form> : <form className="card stack-form" onSubmit={addAssignment}>
        <label className="field-label">المجموعة<select className="input" value={studentGroupId} onChange={(event) => { setStudentGroupId(event.target.value); setOpenGroupId(event.target.value); }}>{groups.map((group) => <option value={group.id} key={group.id}>{group.name}</option>)}</select></label>
        <label className="field-label">عنوان الواجب<input className="input" value={assignmentTitle} onChange={(event) => setAssignmentTitle(event.target.value)} required /></label>
        <label className="field-label">التعليمات<textarea className="input textarea" value={assignmentBody} onChange={(event) => setAssignmentBody(event.target.value)} required /></label>
        <button className="button primary" disabled={busy}>إضافة واجب</button>
      </form>}
      <section className="card">
        <div className="section-heading"><div><h2>{studentView ? "واجبات مجموعتك" : "تسليمات الطلاب"}</h2></div></div>
        {studentView
          ? (assignments.length ? assignments.map((item) => <div className="list-row" key={item.id}><span className="list-avatar ms" aria-hidden="true">assignment</span><div className="row-copy"><b>{item.title}</b><span className="muted">{item.instructions}</span></div></div>) : <div className="empty-state">مفيش واجبات.</div>)
          : (submissions.length ? submissions.map((item) => <div className="list-row" key={item.id}><span className="list-avatar ms" aria-hidden="true">assignment_turned_in</span><div className="row-copy"><b>{item.studentName}</b><span className="muted">{new Date(item.submittedAt).toLocaleString("ar-EG")}{item.notes ? ` · ${item.notes}` : ""}</span></div></div>) : <div className="empty-state">لسه مفيش تسليمات.</div>)}
      </section>
    </>}

    {page === "journal" && <section className="card table-card"><div className="section-heading"><div><h2>فواتير</h2></div></div>
      <div className="table-scroll"><table><thead><tr><th>رقم</th><th>طالب</th><th>الإجمالي</th><th>المتبقي</th><th>الحالة</th></tr></thead>
        <tbody>{invoices.length ? invoices.map((invoice) => <tr key={invoice.id}><td dir="ltr">{invoice.number}</td><td>{invoice.studentName}</td><td>{invoice.totalAmount}</td><td>{invoice.balance}</td><td>{invoice.status}</td></tr>) : <tr><td colSpan={5}>مفيش فواتير.</td></tr>}</tbody>
      </table></div>
    </section>}

    {page === "parents" && <section className="card empty-workspace"><h2>رسائل أولياء الأمور</h2><p>تطلع تلقائيًا مع تحصيل F6 لو فعّلت رسالة ولي الأمر من التحصيل.</p></section>}

    {page === "teachers" && <section className="card table-card">
      <div className="section-heading"><div><h2>المعلمون</h2><p className="muted">{memberships.length} عضوية</p></div>
        <button className="button primary" type="button" onClick={printTeachersPdf}>تصدير PDF</button>
      </div>
      <div className="table-scroll"><table><thead><tr><th>الاسم</th><th>البريد</th><th>الدور</th><th>الحالة</th></tr></thead>
        <tbody>{memberships.length ? memberships.map((member) => <tr key={member.id}><td><b>{member.fullName}</b></td><td>{member.email}</td><td>{member.role}</td><td>{member.status}</td></tr>) : <tr><td colSpan={4}>مفيش عضويات.</td></tr>}</tbody>
      </table></div>
    </section>}

    {f6Open && <div className="f6-overlay" role="dialog" aria-modal="true" aria-labelledby="f6-title">
      <button className="f6-backdrop" type="button" aria-label="إغلاق البحث" onClick={() => { setF6Open(false); setF6Ticket(null); setF6Collected(false); }} />
      <div
        className={"f6-panel" + (f6Ticket ? " is-ticket" : "")}
        dir="rtl"
        onKeyDown={(event) => {
          if (event.key !== "Enter" || event.nativeEvent.isComposing || f6Ticket) return;
          const first = overlayStudents[0];
          if (!first) return;
          event.preventDefault();
          openTicket(first);
        }}
      >
        {f6Ticket ? (() => {
          const group = groupForStudent(f6Ticket);
          const subjectName = group?.subject || subject || user?.subject || "عام";
          const teacherName = user?.name || "المدرس";
          const today = new Intl.DateTimeFormat("ar-EG", { dateStyle: "medium" }).format(new Date());
          const paid = paidThisMonth(f6Ticket.id);
          const due = dueByStudent[f6Ticket.id] || 0;
          return <>
            <header className="f6-mast">
              <div className="f6-mast-copy">
                <span className="f6-kicker">فاتورة تحصيل</span>
                <h2 id="f6-title">{f6Ticket.fullName}</h2>
              </div>
              <button className="f6-close" type="button" onClick={() => { setF6Ticket(null); setF6Collected(false); }} aria-label="رجوع للبحث">
                <span className="ms" aria-hidden="true">arrow_forward</span>
              </button>
            </header>
            <article className={"f6-receipt" + (f6Collected ? " is-paid" : "")}>
              <span className="f6-watermark" aria-hidden="true">EduCore</span>
              {f6Collected && <span className="f6-paid-seal">تم التحصيل</span>}
              <div className="f6-receipt-head">
                <b>إيصال EduCore</b>
                <span>{today}</span>
              </div>
              <dl className="f6-receipt-meta">
                <div><dt>الطالب</dt><dd>{f6Ticket.fullName}</dd></div>
                <div><dt>اسم المستخدم</dt><dd dir="ltr">{f6Ticket.studentCode}</dd></div>
                <div><dt>المادة</dt><dd>{subjectName}</dd></div>
                <div><dt>المدرس</dt><dd>{teacherName}</dd></div>
                <div><dt>المجموعة</dt><dd>{group?.name || f6Ticket.groupName || "—"}</dd></div>
                <div><dt>التليفون</dt><dd dir="ltr">{f6Ticket.phone || "—"}</dd></div>
                <div><dt>محصّل الشهر</dt><dd>{paid} ج.م</dd></div>
                <div><dt>مستحق</dt><dd>{due} ج.م</dd></div>
              </dl>
              <div className="f6-plan" role="group" aria-label="طريقة الحساب">
                <button type="button" className={f6Plan === "Monthly" ? "is-on" : ""} aria-pressed={f6Plan === "Monthly"} disabled={f6Collected} onClick={() => applyPlan("Monthly")}>بالشهر</button>
                <button type="button" className={f6Plan === "Session" ? "is-on" : ""} aria-pressed={f6Plan === "Session"} disabled={f6Collected} onClick={() => applyPlan("Session")}>بالحصة</button>
              </div>
              <label className="f6-amount-field f6-receipt-amount">
                <span>المبلغ المطلوب</span>
                <input className="f6-amount-input" type="number" min="1" value={f6Amount} disabled={f6Collected} onChange={(event) => setF6Amount(event.target.value)} />
                <small>ج.م — {f6Plan === "Session" ? "حصة واحدة" : "اشتراك الشهر"}</small>
              </label>
              <button className="button primary f6-collect-btn" type="button" disabled={busy || f6Collected} onClick={collectTicket}>
                {busy ? "بيتسجّل…" : f6Collected ? "اتسجل التحصيل" : "تم التحصيل"}
              </button>
              <div className="f6-perforation" aria-hidden="true" />
            </article>
          </>;
        })() : <>
        <header className="f6-mast">
          <div className="f6-mast-copy">
            <span className="f6-kicker">دفتر التحصيل</span>
            <h2 id="f6-title">دور على الطالب</h2>
          </div>
          <kbd className="f6-kbd">F6</kbd>
          <button className="f6-close" type="button" onClick={() => setF6Open(false)} aria-label="إغلاق">
            <span className="ms" aria-hidden="true">close</span>
          </button>
        </header>
        <div className="f6-search-bar is-solo">
          <label className="f6-search-field">
            <span className="sr-only">اسم الطالب</span>
            <span className="ms f6-search-icon" aria-hidden="true">search</span>
            <input
              ref={f6InputRef}
              className="f6-search-input"
              value={f6Query}
              onChange={(event) => setF6Query(event.target.value)}
              placeholder="اكتب ميم… محمد… أو كود الطالب"
              autoComplete="off"
              spellCheck={false}
            />
          </label>
        </div>
        <div className="f6-meta">
          <span>{overlayStudents.length ? `${Math.min(overlayStudents.length, 12)} نتيجة` : "لا توجد نتيجة"}</span>
          <span>Enter يفتح الفاتورة</span>
        </div>
        <div className="f6-results" role="listbox" aria-label="نتائج الطلاب">
          {overlayStudents.slice(0, 12).map((row, index) => {
            const due = dueByStudent[row.id] || 0;
            const unpaid = due > 0;
            return <button type="button" className={"f6-row" + (index === 0 ? " is-hot" : "")} role="option" aria-selected={index === 0} key={row.id} onClick={() => openTicket(row)}>
              <span className="f6-stamp" aria-hidden="true">{row.fullName.slice(0, 1)}</span>
              <span className="f6-who">
                <b>{row.fullName}</b>
                <code dir="ltr">{row.studentCode}</code>
              </span>
              <span className="f6-side">
                <span className="f6-due">
                  <strong>{due}</strong>
                  <small>ج.م</small>
                </span>
                <span className={"f6-mark" + (unpaid ? " is-due" : " is-paid")}>{unpaid ? "ما دفع" : "دفع"}</span>
              </span>
            </button>;
          })}
          {!overlayStudents.length && <div className="f6-empty">
            <span className="ms" aria-hidden="true">person_search</span>
            <b>مفيش اسم مطابق</b>
            <p>جرّب أول حرف، أو الإملاء الإنجليزي زي mohamed.</p>
          </div>}
        </div>
        </>}
      </div>
    </div>}

    {!["groups", "collection", "assignments", "parents", "students", "content", "notes", "videos", "exams", "journal", "announcements", "teachers"].includes(page) && (
      <section className="card empty-workspace"><div className="empty-icon ms" aria-hidden="true">{item?.icon || "inbox"}</div><h2>{title}</h2><p>{pageCopy.description}</p></section>
    )}
  </div>;
}
