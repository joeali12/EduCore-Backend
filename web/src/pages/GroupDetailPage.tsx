import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { useAuth } from "../contexts/AuthContext";
import { useWorkspaceTabsOptional } from "../contexts/WorkspaceTabsContext";
import { academicService, examsService, financeService, learningService } from "../services";
import type {
  Announcement,
  Assignment,
  ClassSession,
  ExamRecord,
  FileObject,
  GroupAttendanceSummary,
  GroupRecord,
  Invoice,
  StudentRecord,
} from "../services/api-types";
import type { Role } from "../types";
import { exportExamDocxClient, printUniversityExamBooklet } from "../lib/exam-export";

type DetailTab = "roster" | "attendance" | "exams" | "content";

const ATT_LABELS: Record<string, { label: string; cls: string }> = {
  Present: { label: "حاضر", cls: "status-ok" },
  Absent: { label: "غائب", cls: "status-danger" },
  Late: { label: "متأخر", cls: "status-warn" },
  Excused: { label: "معذور", cls: "" },
};

function normalizePhone(raw: string | null | undefined) {
  const digits = String(raw || "").replace(/[^\d]/g, "");
  if (!digits) return "";
  if (digits.startsWith("01") && digits.length === 11) return `20${digits.slice(1)}`;
  return digits;
}

export function GroupDetailPage({ groupId, role, subject }: { groupId: string; role: Role; subject?: string }) {
  const { user } = useAuth();
  const tabsCtx = useWorkspaceTabsOptional();
  const canManage = role === "admin" || role === "solo" || role === "secretary";
  const canSeeFinance = role === "admin" || role === "solo" || role === "secretary";
  const canEditExams = role !== "secretary" && role !== "student";

  const [tab, setTab] = useState<DetailTab>("roster");
  const [group, setGroup] = useState<GroupRecord | null>(null);
  const [allGroups, setAllGroups] = useState<GroupRecord[]>([]);
  const [roster, setRoster] = useState<StudentRecord[]>([]);
  const [attSummary, setAttSummary] = useState<GroupAttendanceSummary | null>(null);
  const [sessions, setSessions] = useState<ClassSession[]>([]);
  const [selectedSessionId, setSelectedSessionId] = useState("");
  const [sessionTitle, setSessionTitle] = useState("");
  const [attMap, setAttMap] = useState<Record<string, string>>({});
  const [exams, setExams] = useState<ExamRecord[]>([]);
  const [files, setFiles] = useState<FileObject[]>([]);
  const [announcements, setAnnouncements] = useState<Announcement[]>([]);
  const [assignments, setAssignments] = useState<Assignment[]>([]);
  const [invoices, setInvoices] = useState<Invoice[]>([]);
  const [rosterSearch, setRosterSearch] = useState("");

  const [annTitle, setAnnTitle] = useState("");
  const [annBody, setAnnBody] = useState("");
  const [assignTitle, setAssignTitle] = useState("");
  const [assignBody, setAssignBody] = useState("");
  const [transferStudent, setTransferStudent] = useState<StudentRecord | null>(null);
  const [transferTargetId, setTransferTargetId] = useState("");

  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState("");
  const [error, setError] = useState("");
  const [qrScanInput, setQrScanInput] = useState("");
  const [qrResult, setQrResult] = useState<{ student: StudentRecord; due: number } | null>(null);
  const [scheduleOpen, setScheduleOpen] = useState(false);
  const [schedDays, setSchedDays] = useState<string[]>([]);
  const [schedTime, setSchedTime] = useState("16:00");

  const loadAll = useCallback(async () => {
    setBusy(true);
    setError("");
    try {
      const [grp, groupsPage, studentsPage, summary, sessList, examsPage, fileList, annList, assignList, invPage] =
        await Promise.all([
          academicService.group(groupId),
          academicService.groups(undefined, 50).catch(() => ({ items: [] as GroupRecord[] })),
          academicService.groupStudents(groupId, undefined, 100),
          academicService.groupAttendanceSummary(groupId).catch(() => null),
          academicService.groupSessions(groupId).catch(() => [] as ClassSession[]),
          examsService.list(undefined, 100).catch(() => ({ items: [] as ExamRecord[] })),
          learningService.listFiles(groupId).catch(() => [] as FileObject[]),
          academicService.announcements(groupId).catch(() => [] as Announcement[]),
          academicService.assignments(groupId).catch(() => [] as Assignment[]),
          canSeeFinance ? financeService.invoices(undefined, 100).catch(() => ({ items: [] as Invoice[] })) : Promise.resolve({ items: [] as Invoice[] }),
        ]);

      setGroup(grp);
      setSchedDays(grp.scheduleDays || []);
      if (grp.scheduleTime) setSchedTime(grp.scheduleTime.slice(0, 5));
      setAllGroups(groupsPage.items);
      setRoster(studentsPage.items);
      setAttSummary(summary);
      setSessions(sessList);
      if (sessList.length > 0 && (!selectedSessionId || !sessList.some((s) => s.id === selectedSessionId))) {
        setSelectedSessionId(sessList[0].id);
      }
      setExams(examsPage.items.filter((e) => e.groupId === groupId));
      setFiles(fileList);
      setAnnouncements(annList);
      setAssignments(assignList);
      setInvoices(invPage.items);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر تحميل بيانات المجموعة.");
    } finally {
      setBusy(false);
    }
  }, [groupId, canSeeFinance, selectedSessionId]);

  useEffect(() => {
    void loadAll();
  }, [groupId]);

  useEffect(() => {
    if (!selectedSessionId) {
      setAttMap({});
      return;
    }
    academicService
      .attendanceForSession(selectedSessionId)
      .then((records) => {
        const next: Record<string, string> = {};
        for (const r of records) next[r.studentId] = r.status;
        setAttMap(next);
      })
      .catch(() => setAttMap({}));
  }, [selectedSessionId]);

  const summaryByStudent = useMemo(() => {
    const map = new Map<string, GroupAttendanceSummary["students"][number]>();
    for (const item of attSummary?.students || []) {
      map.set(item.studentId, item);
    }
    return map;
  }, [attSummary]);

  const dueByStudent = useMemo(() => {
    const map: Record<string, number> = {};
    for (const inv of invoices) {
      if (inv.studentId && inv.balance > 0) {
        map[inv.studentId] = (map[inv.studentId] || 0) + inv.balance;
      }
    }
    return map;
  }, [invoices]);

  const totalAttMarks = (attSummary?.presentTotal || 0) + (attSummary?.absentTotal || 0) + (attSummary?.lateTotal || 0);
  const attendancePct = totalAttMarks > 0
    ? Math.round((((attSummary?.presentTotal || 0) + (attSummary?.lateTotal || 0)) / totalAttMarks) * 100)
    : 100;

  const groupDueTotal = roster.reduce((sum, s) => sum + (dueByStudent[s.id] || 0), 0);

  const filteredRoster = useMemo(() => {
    const q = rosterSearch.trim().toLowerCase();
    if (!q) return roster;
    return roster.filter(
      (s) =>
        s.fullName.toLowerCase().includes(q) ||
        s.studentCode.toLowerCase().includes(q) ||
        (s.phone || "").includes(q),
    );
  }, [roster, rosterSearch]);

  const sessionCounts = useMemo(() => {
    let present = 0;
    let absent = 0;
    let late = 0;
    for (const s of roster) {
      const st = attMap[s.id];
      if (st === "Present") present += 1;
      else if (st === "Absent") absent += 1;
      else if (st === "Late") late += 1;
    }
    return { present, absent, late };
  }, [attMap, roster]);

  const startTodaySession = async () => {
    setBusy(true);
    setError("");
    try {
      const now = new Date();
      const end = new Date(now.getTime() + 90 * 60 * 1000);
      const label = sessionTitle.trim() || `حصة ${new Intl.DateTimeFormat("ar-EG", { dateStyle: "medium" }).format(now)}`;
      const created = await academicService.createSession(groupId, {
        title: label,
        startsAt: now.toISOString(),
        endsAt: end.toISOString(),
      });
      setSessionTitle("");
      setSelectedSessionId(created.id);
      setTab("attendance");
      setNotice("تم فتح حصة جديدة لتسجيل الحضور.");
      await loadAll();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر إنشاء الحصة.");
    } finally {
      setBusy(false);
    }
  };

  const quickQrCheckIn = async (e: FormEvent) => {
    e.preventDefault();
    const raw = qrScanInput.trim();
    if (!raw) return;
    setError("");
    const normalized = raw.toLowerCase();
    const match = roster.find(
      (s) =>
        s.studentCode.toLowerCase() === normalized ||
        (s.qrPayload || "").toLowerCase() === normalized ||
        normalized.includes(s.studentCode.toLowerCase()),
    );
    if (!match) {
      setError(`لم يتم العثور على طالب مسجّل بالكود أو QR: ${raw}`);
      return;
    }

    let targetSessionId = selectedSessionId;
    if (!targetSessionId) {
      const now = new Date();
      const end = new Date(now.getTime() + 90 * 60 * 1000);
      const created = await academicService.createSession(groupId, {
        title: `حصة ${new Intl.DateTimeFormat("ar-EG", { dateStyle: "medium" }).format(now)}`,
        startsAt: now.toISOString(),
        endsAt: end.toISOString(),
      });
      targetSessionId = created.id;
      setSelectedSessionId(created.id);
      setSessions((prev) => [created, ...prev]);
    }

    setAttMap((curr) => ({ ...curr, [match.id]: "Present" }));
    await academicService.recordAttendance(targetSessionId, [{ studentId: match.id, status: "Present" }]);
    const fresh = await academicService.groupAttendanceSummary(groupId).catch(() => null);
    if (fresh) setAttSummary(fresh);
    setQrResult({ student: match, due: dueByStudent[match.id] || 0 });
    setQrScanInput("");
    setNotice(`تم تسجيل حضور ${match.fullName} بالكود/QR فوراً!`);
  };

  const saveGroupSchedule = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      const updated = await academicService.updateSchedule(groupId, {
        days: schedDays,
        time: schedDays.length > 0 ? (schedTime.length === 5 ? `${schedTime}:00` : schedTime) : null,
      });
      setGroup(updated);
      setScheduleOpen(false);
      setNotice("تم تحديث جدول الحصص الأسبوعي للمجموعة.");
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر حفظ الجدول الأسبوعي.");
    } finally {
      setBusy(false);
    }
  };

  const markAttendance = async (studentId: string, status: "Present" | "Absent" | "Late") => {
    if (!selectedSessionId) return;
    setAttMap((curr) => ({ ...curr, [studentId]: status }));
    try {
      await academicService.recordAttendance(selectedSessionId, [{ studentId, status }]);
      const fresh = await academicService.groupAttendanceSummary(groupId).catch(() => null);
      if (fresh) setAttSummary(fresh);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر حفظ الحضور.");
    }
  };

  const confirmTransfer = async (event: FormEvent) => {
    event.preventDefault();
    if (!transferStudent || !transferTargetId) return;
    setBusy(true);
    setError("");
    try {
      await academicService.transferStudent(transferStudent.id, {
        fromGroupId: groupId,
        toGroupId: transferTargetId,
      });
      setNotice(`تم نقل ${transferStudent.fullName} بنجاح.`);
      setTransferStudent(null);
      await loadAll();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "فشل نقل الطالب.");
    } finally {
      setBusy(false);
    }
  };

  const removeStudent = async (student: StudentRecord) => {
    setBusy(true);
    setError("");
    try {
      await academicService.unenroll(groupId, student.id);
      setNotice(`تمت إزالة ${student.fullName} من المجموعة.`);
      await loadAll();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر إزالة الطالب.");
    } finally {
      setBusy(false);
    }
  };

  const uploadGroupFile = async (list: FileList | null) => {
    if (!list?.length) return;
    setBusy(true);
    setError("");
    try {
      for (const file of [...list]) {
        await learningService.uploadFile(file, groupId);
      }
      setNotice(`تم رفع ${list.length} ملف للمجموعة بنجاح.`);
      await loadAll();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "فشل رفع الملف.");
    } finally {
      setBusy(false);
    }
  };

  const postAnnouncement = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      await academicService.createAnnouncement(groupId, { title: annTitle.trim(), body: annBody.trim() });
      setAnnTitle("");
      setAnnBody("");
      setNotice("تم نشر الإعلان لطلاب المجموعة.");
      await loadAll();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر نشر الإعلان.");
    } finally {
      setBusy(false);
    }
  };

  const postAssignment = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError("");
    try {
      await academicService.createAssignment(groupId, { title: assignTitle.trim(), instructions: assignBody.trim() });
      setAssignTitle("");
      setAssignBody("");
      setNotice("تمت إضافة الواجب للمجموعة.");
      await loadAll();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر إضافة الواجب.");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="workspace-page group-detail-page">
      <section className="group-hero card">
        <div className="group-hero-top">
          <div>
            <div className="exec-eyebrow-row" style={{ marginBottom: "8px" }}>
              <span className="status status-ok">{group?.subject || subject || "مادة تعليمية"}</span>
              <span className="status status-dark">{group?.academicYear || "2026-2027"}</span>
              {group && <span className="status">{group.monthlyFee.toLocaleString("ar-EG")} ج.م / شهر</span>}
            </div>
            <h1>{group?.name || "تفاصيل المجموعة"}</h1>
            {group?.description && <p className="muted" style={{ marginTop: "4px" }}>{group.description}</p>}
            <div className="row-actions" style={{ marginTop: "8px" }}>
              {(group?.scheduleDays || []).length > 0 ? (
                <span className="status status-ok">
                  الجدول: {group!.scheduleDays!.join(" · ")} {group?.scheduleTime ? `— ${group.scheduleTime.slice(0, 5)}` : ""}
                </span>
              ) : (
                <span className="muted small-text">لم يُحدد جدول أسبوعي بعد</span>
              )}
              {role !== "student" && role !== "secretary" && (
                <button type="button" className="text-button" onClick={() => setScheduleOpen((v) => !v)}>
                  {scheduleOpen ? "إغلاق الجدول" : "تعديل المواعيد الأسبوعية"}
                </button>
              )}
            </div>
          </div>
          <div className="row-actions">
            {canEditExams && tabsCtx && (
              <button type="button" className="button primary compact" onClick={() => tabsCtx.openExamsForGroup(groupId)}>
                <span className="ms" aria-hidden="true">quiz</span>
                إنشاء امتحان للمجموعة
              </button>
            )}
            <button type="button" className="button secondary compact" disabled={busy} onClick={() => { void loadAll(); }}>
              <span className="ms" aria-hidden="true">refresh</span>
              تحديث
            </button>
            {tabsCtx && (
              <button type="button" className="button outline compact" onClick={() => tabsCtx.openOrFocusTab("groups")}>
                كل المجموعات
              </button>
            )}
          </div>
        </div>

        <div className="group-kpi-strip">
          <div className="stat-chip">
            <b>{roster.length}{group?.capacity ? ` / ${group.capacity}` : ""}</b>
            <span>طالب نشط</span>
          </div>
          <div className="stat-chip">
            <b>{attendancePct}%</b>
            <span>نسبة الحضور ({attSummary?.presentTotal ?? 0} حضور · {attSummary?.absentTotal ?? 0} غياب)</span>
          </div>
          <div className="stat-chip">
            <b>{sessions.length}</b>
            <span>حصة مسجلة</span>
          </div>
          <div className="stat-chip">
            <b>{exams.length}</b>
            <span>امتحانات ({exams.filter((e) => /approv|publish/i.test(e.status)).length} منشور)</span>
          </div>
          {canSeeFinance ? (
            <div className="stat-chip">
              <b>{groupDueTotal.toLocaleString("ar-EG")} ج.م</b>
              <span>إجمالي المتأخرات على المجموعة</span>
            </div>
          ) : (
            <div className="stat-chip">
              <b>{files.length}</b>
              <span>مذكرة وفيديو مرفوع</span>
            </div>
          )}
        </div>

        {scheduleOpen && (
          <form className="card" style={{ padding: "14px", display: "grid", gap: "10px" }} onSubmit={saveGroupSchedule}>
            <b>اختر أيام الحصة الأسبوعية والساعة</b>
            <div className="filter-pills">
              {[
                ["Saturday", "السبت"], ["Sunday", "الأحد"], ["Monday", "الإثنين"],
                ["Tuesday", "الثلاثاء"], ["Wednesday", "الأربعاء"], ["Thursday", "الخميس"], ["Friday", "الجمعة"],
              ].map(([val, ar]) => {
                const on = schedDays.includes(val);
                return (
                  <button
                    key={val}
                    type="button"
                    className={"pill-btn" + (on ? " active" : "")}
                    onClick={() => setSchedDays((curr) => (on ? curr.filter((x) => x !== val) : [...curr, val]))}
                  >
                    {ar}
                  </button>
                );
              })}
            </div>
            <div className="row-actions">
              <label className="field-label" style={{ width: "160px" }}>
                الميعاد
                <input className="input" type="time" value={schedTime} onChange={(e) => setSchedTime(e.target.value)} />
              </label>
              <button type="submit" className="button primary compact" disabled={busy} style={{ alignSelf: "flex-end" }}>حفظ الجدول</button>
            </div>
          </form>
        )}
      </section>

      {notice && <div className="inline-notice" role="status">{notice}</div>}
      {error && <div className="inline-notice error-notice" role="alert">{error}</div>}

      <div className="ai-tabs" role="tablist" aria-label="أقسام المجموعة">
        <button type="button" role="tab" aria-selected={tab === "roster"} className={"ai-tab" + (tab === "roster" ? " active" : "")} onClick={() => setTab("roster")}>
          <span className="ms" aria-hidden="true">school</span>
          الطلاب والموقف الشامل ({roster.length})
        </button>
        <button type="button" role="tab" aria-selected={tab === "attendance"} className={"ai-tab" + (tab === "attendance" ? " active" : "")} onClick={() => setTab("attendance")}>
          <span className="ms" aria-hidden="true">fact_check</span>
          الحضور والغياب ({sessions.length})
        </button>
        <button type="button" role="tab" aria-selected={tab === "exams"} className={"ai-tab" + (tab === "exams" ? " active" : "")} onClick={() => setTab("exams")}>
          <span className="ms" aria-hidden="true">quiz</span>
          الامتحانات والنتائج ({exams.length})
        </button>
        <button type="button" role="tab" aria-selected={tab === "content"} className={"ai-tab" + (tab === "content" ? " active" : "")} onClick={() => setTab("content")}>
          <span className="ms" aria-hidden="true">folder_open</span>
          المذكرات والإعلانات ({files.length + announcements.length})
        </button>
      </div>

      {tab === "roster" && (
        <section className="card table-card">
          <div className="section-heading">
            <div>
              <h2>سجل طلاب المجموعة الكامل</h2>
              <p className="muted">تفاصيل حضور كل طالب، آخر حالة، والوضع المالي</p>
            </div>
            <input
              className="search-input"
              placeholder="بحث بالاسم أو الكود…"
              value={rosterSearch}
              onChange={(e) => setRosterSearch(e.target.value)}
            />
          </div>
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th>الطالب</th>
                  <th>الكود / اليوزر</th>
                  <th>إحصاء الحضور</th>
                  <th>آخر حصة</th>
                  {canSeeFinance && <th>الموقف المالي</th>}
                  <th>إجراءات</th>
                </tr>
              </thead>
              <tbody>
                {filteredRoster.length ? filteredRoster.map((student) => {
                  const st = summaryByStudent.get(student.id);
                  const totalS = (st?.presentCount || 0) + (st?.absentCount || 0) + (st?.lateCount || 0);
                  const rate = totalS > 0 ? Math.round((((st?.presentCount || 0) + (st?.lateCount || 0)) / totalS) * 100) : null;
                  const lastMeta = st?.lastStatus ? ATT_LABELS[st.lastStatus] : null;
                  const due = dueByStudent[student.id] || 0;
                  const phoneDigits = normalizePhone(student.guardianPhone || student.phone);

                  return (
                    <tr key={student.id}>
                      <td>
                        <b>{student.fullName}</b>
                        {student.phone && <span className="sub-cell" dir="ltr">{student.phone}</span>}
                      </td>
                      <td dir="ltr"><code>{student.studentCode}</code></td>
                      <td>
                        <div className="att-stat-pills">
                          <span className="att-pill ok">حضر {st?.presentCount ?? 0}</span>
                          <span className="att-pill danger">غاب {st?.absentCount ?? 0}</span>
                          {(st?.lateCount ?? 0) > 0 && <span className="att-pill warn">متأخر {st?.lateCount}</span>}
                          {rate !== null && <small className="muted">{rate}%</small>}
                        </div>
                      </td>
                      <td>
                        {lastMeta ? <span className={"status " + lastMeta.cls}>{lastMeta.label}</span> : <span className="muted">لم يُسجل</span>}
                      </td>
                      {canSeeFinance && (
                        <td>
                          {due > 0 ? <span className="status status-warn">متبقي {due} ج.م</span> : <span className="status status-ok">مسدد</span>}
                        </td>
                      )}
                      <td>
                        <div className="row-actions">
                          {phoneDigits && (
                            <a
                              className="button whatsapp compact"
                              href={`https://wa.me/${phoneDigits}?text=${encodeURIComponent(`متابعة الطالب ${student.fullName} في مجموعة ${group?.name || ""}`)}`}
                              target="_blank"
                              rel="noreferrer"
                            >
                              واتساب
                            </a>
                          )}
                          {canManage && allGroups.length > 1 && (
                            <button
                              type="button"
                              className="button outline compact"
                              onClick={() => {
                                setTransferStudent(student);
                                setTransferTargetId(allGroups.find((g) => g.id !== groupId)?.id || "");
                              }}
                            >
                              نقل
                            </button>
                          )}
                          {canManage && (
                            <button type="button" className="text-button" onClick={() => { void removeStudent(student); }}>
                              إزالة
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  );
                }) : <tr><td colSpan={canSeeFinance ? 6 : 5}>مفيش طلاب مطابقين للبحث في المجموعة دي.</td></tr>}
              </tbody>
            </table>
          </div>
        </section>
      )}

      {tab === "attendance" && (
        <section className="card" style={{ display: "grid", gap: "14px" }}>
          <div className="section-heading" style={{ marginBottom: 0 }}>
            <div>
              <h2>تسجيل ومتابعة الحضور</h2>
              <p className="muted">افتح حصة النهاردة أو استعرض حضور حصص سابقة</p>
            </div>
            {selectedSessionId && (
              <div className="att-stat-pills">
                <span className="att-pill ok">حضر: {sessionCounts.present}</span>
                <span className="att-pill danger">غاب: {sessionCounts.absent}</span>
                <span className="att-pill warn">متأخر: {sessionCounts.late}</span>
              </div>
            )}
          </div>

          <form className="qr-checkin-bar" onSubmit={quickQrCheckIn}>
            <span className="ms" aria-hidden="true" style={{ color: "var(--accent)" }}>qr_code_scanner</span>
            <input
              className="input"
              placeholder="امسح QR الكارنيه أو اكتب كود الطالب واضغط Enter لتسجيل الحضور فوراً…"
              value={qrScanInput}
              onChange={(e) => setQrScanInput(e.target.value)}
            />
            <button type="submit" className="button primary compact" disabled={busy || !qrScanInput.trim()}>تسجيل سريع</button>
          </form>

          {qrResult && (
            <div className="inline-notice" style={{ justifyContent: "space-between" }}>
              <span>✓ تم تحضير: <b>{qrResult.student.fullName}</b> (<code dir="ltr">{qrResult.student.studentCode}</code>)</span>
              <span className={"status " + (qrResult.due > 0 ? "status-warn" : "status-ok")}>
                {qrResult.due > 0 ? `متبقي عليه ${qrResult.due} ج.م` : "مسدد ✓"}
              </span>
            </div>
          )}

          <div className="filter-toolbar" style={{ marginBottom: 0 }}>
            <label className="field-label">
              الحصة المحددة
              <select className="input" value={selectedSessionId} onChange={(e) => setSelectedSessionId(e.target.value)}>
                {sessions.length === 0 && <option value="">لا توجد حصص مسجلة بعد</option>}
                {sessions.map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.title} ({new Intl.DateTimeFormat("ar-EG", { dateStyle: "short" }).format(new Date(s.startsAt))})
                  </option>
                ))}
              </select>
            </label>
            <label className="field-label">
              عنوان حصة جديدة
              <input className="input" value={sessionTitle} onChange={(e) => setSessionTitle(e.target.value)} placeholder="مثال: شرح الفصل الثالث" />
            </label>
            <button type="button" className="button primary" disabled={busy} onClick={() => { void startTodaySession(); }}>
              فتح حصة اليوم
            </button>
          </div>

          {selectedSessionId && roster.length > 0 ? (
            <div className="table-scroll">
              <table>
                <thead><tr><th>الطالب</th><th>الكود</th><th>تسجيل الحالة</th></tr></thead>
                <tbody>
                  {roster.map((student) => {
                    const st = attMap[student.id] || "";
                    return (
                      <tr key={student.id}>
                        <td><b>{student.fullName}</b></td>
                        <td dir="ltr"><code>{student.studentCode}</code></td>
                        <td>
                          <div className="filter-pills">
                            <button type="button" className={"pill-btn" + (st === "Present" ? " active" : "")} onClick={() => { void markAttendance(student.id, "Present"); }}>حاضر</button>
                            <button type="button" className={"pill-btn" + (st === "Absent" ? " active" : "")} onClick={() => { void markAttendance(student.id, "Absent"); }}>غائب</button>
                            <button type="button" className={"pill-btn" + (st === "Late" ? " active" : "")} onClick={() => { void markAttendance(student.id, "Late"); }}>متأخر</button>
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          ) : (
            <div className="empty-state">{roster.length === 0 ? "أضف طلاباً للمجموعة أولاً لتسجيل الحضور." : "اضغط «فتح حصة اليوم» للبدء."}</div>
          )}
        </section>
      )}

      {tab === "exams" && (
        <section className="card table-card">
          <div className="section-heading">
            <div>
              <h2>امتحانات {group?.name}</h2>
              <p className="muted">{exams.length} امتحان مسجل</p>
            </div>
            {canEditExams && tabsCtx && (
              <button type="button" className="button primary compact" onClick={() => tabsCtx.openExamsForGroup(groupId)}>
                تصميم / رفع امتحان جديد
              </button>
            )}
          </div>
          {exams.length ? exams.map((exam) => {
            const approved = /approv|publish/i.test(exam.status);
            return (
              <div className="list-row" style={{ paddingInline: "21px" }} key={exam.id}>
                <span className="list-avatar ms" aria-hidden="true">quiz</span>
                <div className="row-copy">
                  <b>{exam.title}</b>
                  <span className="muted">{exam.questions.length} سؤال · {exam.totalMarks} درجة</span>
                </div>
                <div className="row-actions">
                  <span className={"status " + (approved ? "status-ok" : "status-warn")}>{approved ? "منشور" : "مسودة"}</span>
                  <button
                    type="button"
                    className="button outline compact"
                    onClick={() => {
                      void exportExamDocxClient(exam.questions, {
                        title: exam.title,
                        instructions: exam.instructions,
                        subject: group?.subject || subject || "عام",
                        groupName: group?.name || "المجموعة",
                        teacherName: user?.name || "المدرس",
                        tenantName: user?.tenantName || "EduCore",
                        totalMarks: exam.totalMarks,
                      });
                    }}
                  >
                    Word
                  </button>
                  <button
                    type="button"
                    className="button secondary compact"
                    onClick={() => {
                      const ok = printUniversityExamBooklet(exam.questions, roster, {
                        title: exam.title,
                        instructions: exam.instructions,
                        subject: group?.subject || subject || "عام",
                        groupName: group?.name || "المجموعة",
                        teacherName: user?.name || "المدرس",
                        tenantName: user?.tenantName || "EduCore",
                        totalMarks: exam.totalMarks,
                      });
                      if (!ok) setError("المتصفح منع نافذة الطباعة.");
                    }}
                  >
                    PDF جامعي ({roster.length || 1} نسخة)
                  </button>
                </div>
              </div>
            );
          }) : <div className="empty-state">مفيش امتحانات للمجموعة دي لسه.</div>}
        </section>
      )}

      {tab === "content" && (
        <div className="group-content-grid">
          <section className="card" style={{ display: "grid", gap: "12px" }}>
            <div className="section-heading" style={{ marginBottom: 0 }}>
              <div><h2>المذكرات والفيديوهات</h2><p className="muted">{files.length} ملف متاح للمجموعة</p></div>
              <label className="button secondary compact" style={{ cursor: "pointer" }}>
                رفع ملف جديد
                <input type="file" multiple hidden onChange={(e) => { void uploadGroupFile(e.target.files); }} />
              </label>
            </div>
            {files.length ? files.map((file) => (
              <div className="list-row" key={file.id}>
                <span className="list-avatar ms" aria-hidden="true">{file.contentType.startsWith("video/") ? "play_circle" : "description"}</span>
                <div className="row-copy">
                  <b>{file.fileName}</b>
                  <span className="muted">{(file.sizeBytes / 1024).toFixed(1)} KB</span>
                </div>
                <button
                  type="button"
                  className="button outline compact"
                  onClick={async () => {
                    try {
                      const t = await learningService.downloadTicket(file.id);
                      window.open(t.downloadUrl, "_blank", "noopener,noreferrer");
                    } catch { setError("تعذر فتح الملف."); }
                  }}
                >
                  فتح
                </button>
              </div>
            )) : <div className="empty-state">لم يتم رفع ملفات لهذه المجموعة بعد.</div>}
          </section>

          <section className="card" style={{ display: "grid", gap: "12px" }}>
            <h2>إعلان للمجموعة</h2>
            <form className="stack-form" onSubmit={postAnnouncement}>
              <input className="input" placeholder="عنوان الإعلان…" value={annTitle} onChange={(e) => setAnnTitle(e.target.value)} required />
              <textarea className="input textarea" placeholder="نص الإعلان…" value={annBody} onChange={(e) => setAnnBody(e.target.value)} required />
              <button type="submit" className="button primary compact" disabled={busy}>نشر الإعلان</button>
            </form>
            {announcements.slice(0, 4).map((a) => (
              <div className="list-row" key={a.id}>
                <span className="list-avatar ms" aria-hidden="true">campaign</span>
                <div className="row-copy"><b>{a.title}</b><span className="muted">{a.body}</span></div>
              </div>
            ))}
          </section>

          <section className="card" style={{ display: "grid", gap: "12px" }}>
            <h2>الواجبات</h2>
            <form className="stack-form" onSubmit={postAssignment}>
              <input className="input" placeholder="عنوان الواجب…" value={assignTitle} onChange={(e) => setAssignTitle(e.target.value)} required />
              <textarea className="input textarea" placeholder="التعليمات…" value={assignBody} onChange={(e) => setAssignBody(e.target.value)} required />
              <button type="submit" className="button secondary compact" disabled={busy}>إضافة واجب</button>
            </form>
            {assignments.slice(0, 4).map((hw) => (
              <div className="list-row" key={hw.id}>
                <span className="list-avatar ms" aria-hidden="true">assignment</span>
                <div className="row-copy"><b>{hw.title}</b><span className="muted">{hw.instructions}</span></div>
              </div>
            ))}
          </section>
        </div>
      )}

      {transferStudent && (
        <div className="modal-backdrop" role="dialog" aria-modal="true">
          <form className="modal-card" onSubmit={confirmTransfer}>
            <h2>نقل {transferStudent.fullName} لمجموعة أخرى</h2>
            <label className="field-label">
              المجموعة المستهدفة
              <select className="input" value={transferTargetId} onChange={(e) => setTransferTargetId(e.target.value)} required>
                {allGroups.filter((g) => g.id !== groupId).map((g) => (
                  <option key={g.id} value={g.id}>{g.name}</option>
                ))}
              </select>
            </label>
            <div className="modal-actions">
              <button type="button" className="button outline" onClick={() => setTransferStudent(null)}>إلغاء</button>
              <button type="submit" className="button primary" disabled={busy || !transferTargetId}>تأكيد النقل</button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
