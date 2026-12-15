import { useEffect, useMemo, useState, type FormEvent } from "react";
import { useNavigate } from "react-router-dom";
import { PageHeader } from "../components/PageHeader";
import { useAuth } from "../contexts/AuthContext";
import { academicService } from "../services";
import { authService } from "../services/auth.service";
import type { GroupRecord, Membership, StudentRecord } from "../services/api-types";
import { printTeacherSettlementSlip } from "../lib/exam-export";

const PERMISSION_LABELS: [string, string][] = [
  ["students.read", "عرض بيانات الطلاب وأولياء الأمور"],
  ["students.roster.read", "عرض كشف الطلاب"],
  ["students.write", "إضافة وتعديل ونقل الطلاب"],
  ["groups.read", "عرض المجموعات"],
  ["groups.write", "إنشاء وتعديل المجموعات"],
  ["attendance.read", "عرض الحضور والغياب"],
  ["attendance.write", "تسجيل الحضور والغياب"],
  ["exams.read", "عرض الامتحانات والدرجات"],
  ["exams.write", "إنشاء الامتحانات"],
  ["exams.approve", "اعتماد ونشر الامتحانات"],
  ["exams.grade", "رصد وتعديل الدرجات"],
  ["files.read", "فتح وتحميل الملفات"],
  ["files.upload", "رفع المذكرات والفيديوهات"],
  ["content.read", "عرض الإعلانات والواجبات"],
  ["content.write", "إضافة إعلانات وواجبات"],
  ["finance.read", "عرض الفواتير والمدفوعات"],
  ["finance.write", "تحصيل المصروفات وتسجيل الفواتير"],
  ["reports.read", "عرض التقارير والإحصائيات"],
  ["notifications.send", "إرسال إشعارات أولياء الأمور"],
  ["ai.generate", "استخدام الذكاء الاصطناعي والامتحانات الذكية"],
];

const ROLE_DEFAULTS: Record<string, string[]> = {
  Teacher: [
    "groups.read", "students.roster.read", "attendance.read", "attendance.write",
    "exams.read", "exams.write", "exams.grade", "exams.approve",
    "files.read", "files.upload", "content.read", "content.write",
    "alerts.read", "alerts.write", "ai.generate",
  ],
  Secretary: [
    "finance.read", "finance.write", "reports.read", "notifications.send",
    "alerts.read", "students.roster.read", "students.write", "groups.read",
  ],
  Owner: [],
};

const ROLE_AR: Record<string, string> = {
  Owner: "مدير / مالك",
  Teacher: "مدرس",
  Secretary: "سكرتيرة",
  Student: "طالب",
};

export function TeamManagementPage({ mode }: { mode: "teachers" | "staff" }) {
  const { user, enterTeacherWorkspace } = useAuth();
  const navigate = useNavigate();
  const [memberships, setMemberships] = useState<Membership[]>([]);
  const [groups, setGroups] = useState<GroupRecord[]>([]);
  const [students, setStudents] = useState<StudentRecord[]>([]);
  const [roleFilter, setRoleFilter] = useState<"all" | "Teacher" | "Secretary" | "Owner">(mode === "teachers" ? "Teacher" : "all");
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState("");
  const [error, setError] = useState("");

  // Invite form state
  const [inviteEmail, setInviteEmail] = useState("");
  const [inviteName, setInviteName] = useState("");
  const [inviteRole, setInviteRole] = useState<"Teacher" | "Secretary" | "Owner">(mode === "teachers" ? "Teacher" : "Secretary");
  const [invitePerms, setInvitePerms] = useState<string[]>(() => ROLE_DEFAULTS[mode === "teachers" ? "Teacher" : "Secretary"]);
  const [latestInvite, setLatestInvite] = useState<{ url: string; email: string; name: string; role: string } | null>(null);

  // Edit permissions modal state
  const [permTarget, setPermTarget] = useState<Membership | null>(null);
  const [permSelection, setPermSelection] = useState<string[]>([]);

  // Assign group modal state
  const [assignTarget, setAssignTarget] = useState<Membership | null>(null);
  const [assignGroupId, setAssignGroupId] = useState("");

  // Settlement slip modal state
  const [settleTarget, setSettleTarget] = useState<Membership | null>(null);
  const [commissionPct, setCommissionPct] = useState("25");

  const isOwner = user?.role === "admin" || user?.role === "solo";

  const refresh = async () => {
    const [m, g, s] = await Promise.all([
      authService.memberships().catch(() => [] as Membership[]),
      academicService.groups(undefined, 100).catch(() => ({ items: [] as GroupRecord[] })),
      academicService.students(undefined, 200).catch(() => ({ items: [] as StudentRecord[] })),
    ]);
    setMemberships(m);
    setGroups(g.items);
    setStudents(s.items);
    if (!assignGroupId && g.items[0]) setAssignGroupId(g.items[0].id);
  };

  useEffect(() => {
    setRoleFilter(mode === "teachers" ? "Teacher" : "all");
    setInviteRole(mode === "teachers" ? "Teacher" : "Secretary");
    setInvitePerms(ROLE_DEFAULTS[mode === "teachers" ? "Teacher" : "Secretary"]);
    refresh().catch((e) => setError(e instanceof Error ? e.message : "تعذر التحميل"));
  }, [mode]);

  const groupCountsByTeacher = useMemo(() => {
    const map: Record<string, { groups: GroupRecord[]; studentCount: number }> = {};
    for (const g of groups) {
      if (!g.teacherId) continue;
      if (!map[g.teacherId]) map[g.teacherId] = { groups: [], studentCount: 0 };
      map[g.teacherId].groups.push(g);
      map[g.teacherId].studentCount += g.activeEnrollments || 0;
    }
    return map;
  }, [groups]);

  const visibleMembers = useMemo(() => {
    return memberships.filter((m) => {
      if (m.role === "Student") return false;
      if (roleFilter === "all") return true;
      return m.role === roleFilter;
    });
  }, [memberships, roleFilter]);

  const teachersOnly = useMemo(() => memberships.filter((m) => m.role === "Teacher"), [memberships]);

  const switchRoleDefault = (role: "Teacher" | "Secretary" | "Owner") => {
    setInviteRole(role);
    setInvitePerms(ROLE_DEFAULTS[role] || []);
  };

  const submitInvite = async (event: FormEvent) => {
    event.preventDefault();
    setBusy(true); setError(""); setNotice(""); setLatestInvite(null);
    try {
      const res = await authService.invite({
        email: inviteEmail.trim(),
        fullName: inviteName.trim() || undefined,
        role: inviteRole,
        permissions: inviteRole === "Owner" ? undefined : invitePerms,
      });
      if (res.developmentToken) {
        const params = new URLSearchParams({
          token: res.developmentToken,
          email: res.email,
          role: inviteRole,
          ...(inviteName.trim() ? { name: inviteName.trim() } : {}),
        });
        const url = `${window.location.origin}/accept-invite?${params.toString()}`;
        setLatestInvite({ url, email: res.email, name: inviteName.trim() || res.email, role: inviteRole });
      }
      setInviteEmail("");
      setInviteName("");
      setNotice(`تم إنشاء دعوة ${ROLE_AR[inviteRole] || inviteRole} بنجاح.`);
      await refresh();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر إرسال الدعوة");
    } finally {
      setBusy(false);
    }
  };

  const openPermissions = (member: Membership) => {
    setPermTarget(member);
    const current = member.permissions && member.permissions.length > 0
      ? member.permissions
      : (ROLE_DEFAULTS[member.role] || []);
    setPermSelection(current);
  };

  const savePermissions = async (event: FormEvent) => {
    event.preventDefault();
    if (!permTarget) return;
    setBusy(true); setError(""); setNotice("");
    try {
      await authService.updateMembership(permTarget.id, { permissions: permSelection });
      setNotice(`تم تحديث صلاحيات ${permTarget.fullName}.`);
      setPermTarget(null);
      await refresh();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر تحديث الصلاحيات");
    } finally {
      setBusy(false);
    }
  };

  const toggleStatus = async (member: Membership) => {
    setBusy(true); setError(""); setNotice("");
    const nextStatus = member.status === "Active" ? "Suspended" : "Active";
    try {
      await authService.updateMembership(member.id, { status: nextStatus });
      setNotice(nextStatus === "Active" ? `تم تفعيل حساب ${member.fullName}.` : `تم إيقاف حساب ${member.fullName} مؤقتًا.`);
      await refresh();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر تغيير الحالة");
    } finally {
      setBusy(false);
    }
  };

  const confirmAssignGroup = async (event: FormEvent) => {
    event.preventDefault();
    if (!assignTarget || !assignGroupId) return;
    setBusy(true); setError(""); setNotice("");
    try {
      await academicService.assignTeacher(assignGroupId, assignTarget.userId);
      setNotice(`تم ربط المجموعة بالمدرس ${assignTarget.fullName}.`);
      setAssignTarget(null);
      await refresh();
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر ربط المجموعة");
    } finally {
      setBusy(false);
    }
  };

  const enterTeacher = async (member: Membership) => {
    setBusy(true); setError("");
    try {
      await enterTeacherWorkspace(member.userId);
      navigate("/app/home");
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر الدخول لمساحة المدرس");
    } finally {
      setBusy(false);
    }
  };

  const copyText = async (val: string, msg: string) => {
    try { await navigator.clipboard.writeText(val); setNotice(msg); }
    catch { setNotice(val); }
  };

  const printTeachersPdf = () => {
    const rows = visibleMembers
      .map((member) => {
        const stats = groupCountsByTeacher[member.userId];
        return `<tr><td>${member.fullName}</td><td dir="ltr">${member.email}</td><td>${ROLE_AR[member.role] || member.role}</td><td>${stats?.groups.length ?? 0}</td><td>${member.status}</td></tr>`;
      })
      .join("");
    const popup = window.open("", "_blank");
    if (!popup) return;
    popup.document.write(`<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>فريق العمل</title>
      <style>body{font-family:Tahoma,sans-serif;padding:24px}table{width:100%;border-collapse:collapse}th,td{border:1px solid #cbd5e1;padding:8px;text-align:right}th{background:#f8fafc}</style></head>
      <body><h1>قائمة الفريق والمدرسين — EduCore</h1><table><thead><tr><th>الاسم</th><th>البريد</th><th>الدور</th><th>المجموعات</th><th>الحالة</th></tr></thead><tbody>${rows}</tbody></table></body></html>`);
    popup.document.close();
    popup.print();
  };

  const pageTitle = mode === "teachers" ? "إشراف المدرسين" : user?.role === "teacher" ? "السكرتيرة" : "الفريق والسكرتيرة والصلاحيات";
  const pageDesc = mode === "teachers"
    ? "تابع المدرسين ومجموعاتهم، أضف مدرسين جدد، أو ادخل مباشرة على مساحة أي مدرس."
    : "أضف السكرتيرة والمدرسين وحدد صلاحيات كل عضو بدقة.";

  return (
    <div className="workspace-page">
      <PageHeader
        title={pageTitle}
        description={pageDesc}
        action={<button className="button outline" type="button" onClick={printTeachersPdf}>تصدير PDF</button>}
      />

      {notice && <div className="inline-notice" role="status">{notice}</div>}
      {error && <div className="inline-notice error-notice" role="alert">{error}</div>}

      <div className="summary-strip">
        <div className="stat-chip"><b>{teachersOnly.length}</b><span>عدد المدرسين</span></div>
        <div className="stat-chip"><b>{memberships.filter((m) => m.role === "Secretary").length}</b><span>السكرتارية</span></div>
        <div className="stat-chip"><b>{groups.length}</b><span>إجمالي المجموعات</span></div>
        <div className="stat-chip"><b>{students.length}</b><span>إجمالي الطلاب</span></div>
      </div>

      {isOwner && (
        <form className="card stack-form" onSubmit={(e) => { void submitInvite(e); }}>
          <div className="section-heading" style={{ marginBottom: 0 }}>
            <div>
              <h2>{mode === "teachers" ? "إضافة مدرس جديد" : "إضافة عضو جديد (سكرتيرة / مدرس / إدارة)"}</h2>
              <p className="muted">هيطلع رابط تفعيل فوري يفتح به الشخص حسابه ويعيّن كلمة المرور.</p>
            </div>
          </div>
          <div className="form-pair">
            <label className="field-label">الاسم بالكامل<input className="input" value={inviteName} onChange={(e) => setInviteName(e.target.value)} placeholder="مثال: أ/ سارة محمود" required /></label>
            <label className="field-label">البريد الإلكتروني<input className="input" type="email" value={inviteEmail} onChange={(e) => setInviteEmail(e.target.value)} placeholder="name@example.com" dir="ltr" required /></label>
          </div>
          <div className="filter-pills">
            <span className="muted" style={{ fontSize: "12px", fontWeight: 700 }}>الدور:</span>
            <button type="button" className={"pill-btn" + (inviteRole === "Secretary" ? " active" : "")} onClick={() => switchRoleDefault("Secretary")}>سكرتيرة</button>
            {user?.role === "admin" && (
              <>
                <button type="button" className={"pill-btn" + (inviteRole === "Teacher" ? " active" : "")} onClick={() => switchRoleDefault("Teacher")}>مدرس</button>
                <button type="button" className={"pill-btn" + (inviteRole === "Owner" ? " active" : "")} onClick={() => switchRoleDefault("Owner")}>مدير مساعد</button>
              </>
            )}
          </div>
          {inviteRole !== "Owner" && (
            <details className="source-optional">
              <summary>تخصيص الصلاحيات ({invitePerms.length} صلاحية محددة)</summary>
              <div className="perm-grid">
                {PERMISSION_LABELS.map(([code, label]) => (
                  <label className="perm-item" key={code}>
                    <input
                      type="checkbox"
                      checked={invitePerms.includes(code)}
                      onChange={(e) => {
                        setInvitePerms((curr) =>
                          e.target.checked ? [...curr, code] : curr.filter((x) => x !== code),
                        );
                      }}
                    />
                    <span>{label}</span>
                  </label>
                ))}
              </div>
            </details>
          )}
          <button className="button primary" type="submit" disabled={busy}>
            {busy ? "جاري الإنشاء…" : `إرسال دعوة ${ROLE_AR[inviteRole]}`}
          </button>
        </form>
      )}

      {latestInvite && (
        <section className="card generated-account-card">
          <div className="section-heading">
            <div>
              <h2>رابط تفعيل حساب {latestInvite.name}</h2>
              <p className="muted">ابعت الرابط ده للشخص عشان يختار كلمة المرور ويدخل فورًا.</p>
            </div>
            <span className="status status-warn">بانتظار القبول</span>
          </div>
          <div className="generated-account-actions">
            <button type="button" className="button primary" onClick={() => { void copyText(latestInvite.url, "تم نسخ رابط الدعوة."); }}>نسخ رابط التفعيل</button>
            <a className="button whatsapp" href={`https://wa.me/?text=${encodeURIComponent(`أهلًا ${latestInvite.name}، ده رابط تفعيل حسابك على EduCore:\n${latestInvite.url}`)}`} target="_blank" rel="noreferrer">إرسال واتساب</a>
            <a className="button outline" href={latestInvite.url} target="_blank" rel="noreferrer">فتح صفحة التفعيل</a>
          </div>
        </section>
      )}

      <section className="card table-card">
        <div className="section-heading">
          <div>
            <h2>{mode === "teachers" ? "قائمة المدرسين" : "أعضاء الفريق والصلاحيات"}</h2>
            <p className="muted">{visibleMembers.length} عضو</p>
          </div>
          <div className="filter-pills">
            <button type="button" className={"pill-btn" + (roleFilter === "all" ? " active" : "")} onClick={() => setRoleFilter("all")}>الكل</button>
            <button type="button" className={"pill-btn" + (roleFilter === "Teacher" ? " active" : "")} onClick={() => setRoleFilter("Teacher")}>المدرسين</button>
            <button type="button" className={"pill-btn" + (roleFilter === "Secretary" ? " active" : "")} onClick={() => setRoleFilter("Secretary")}>السكرتارية</button>
            <button type="button" className={"pill-btn" + (roleFilter === "Owner" ? " active" : "")} onClick={() => setRoleFilter("Owner")}>الإدارة</button>
          </div>
        </div>
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>العضو</th>
                <th>الدور</th>
                <th>المجموعات / الطلاب</th>
                <th>الحالة</th>
                <th>إجراءات</th>
              </tr>
            </thead>
            <tbody>
              {visibleMembers.length ? visibleMembers.map((member) => {
                const stats = groupCountsByTeacher[member.userId];
                const isSelf = member.userId === user?.id;
                return (
                  <tr key={member.id}>
                    <td>
                      <b>{member.fullName}</b>
                      <span className="sub-cell" dir="ltr">{member.email}</span>
                    </td>
                    <td><span className="status status-dark">{ROLE_AR[member.role] || member.role}</span></td>
                    <td>
                      {member.role === "Teacher"
                        ? `${stats?.groups.length ?? 0} مجموعة · ${stats?.studentCount ?? 0} طالب`
                        : `${member.permissions?.length || 0} صلاحية`}
                    </td>
                    <td>
                      <span className={"status " + (member.status === "Active" ? "status-ok" : "status-warn")}>
                        {member.status === "Active" ? "نشط" : "موقوف"}
                      </span>
                    </td>
                    <td>
                      <div className="row-actions">
                        {isOwner && member.role === "Teacher" && member.status === "Active" && (
                          <button type="button" className="button primary compact" disabled={busy} onClick={() => { void enterTeacher(member); }}>
                            دخول لمساحة المدرس
                          </button>
                        )}
                        {isOwner && member.role === "Teacher" && groups.length > 0 && (
                          <button type="button" className="button outline compact" onClick={() => { setAssignTarget(member); setAssignGroupId(groups[0]?.id || ""); }}>
                            ربط مجموعة
                          </button>
                        )}
                        {isOwner && member.role === "Teacher" && (
                          <button type="button" className="button secondary compact" onClick={() => setSettleTarget(member)}>
                            كشف تسوية
                          </button>
                        )}
                        {isOwner && !isSelf && member.role !== "Owner" && (
                          <>
                            <button type="button" className="button secondary compact" onClick={() => openPermissions(member)}>الصلاحيات</button>
                            <button type="button" className="text-button" onClick={() => { void toggleStatus(member); }}>
                              {member.status === "Active" ? "إيقاف" : "تفعيل"}
                            </button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                );
              }) : (
                <tr><td colSpan={5}>لا يوجد أعضاء مطابقين.</td></tr>
              )}
            </tbody>
          </table>
        </div>
      </section>

      {permTarget && (
        <div className="modal-backdrop" role="dialog" aria-modal="true">
          <form className="modal-card modal-wide" onSubmit={(e) => { void savePermissions(e); }}>
            <div className="section-heading" style={{ marginBottom: 0 }}>
              <div>
                <h2>صلاحيات: {permTarget.fullName}</h2>
                <p className="muted">{ROLE_AR[permTarget.role] || permTarget.role}</p>
              </div>
              <button type="button" className="icon-button" aria-label="إغلاق" onClick={() => setPermTarget(null)}><span className="ms" aria-hidden="true">close</span></button>
            </div>
            <div className="perm-grid">
              {PERMISSION_LABELS.map(([code, label]) => (
                <label className="perm-item" key={code}>
                  <input
                    type="checkbox"
                    checked={permSelection.includes(code)}
                    onChange={(e) => {
                      setPermSelection((curr) =>
                        e.target.checked ? [...curr, code] : curr.filter((x) => x !== code),
                      );
                    }}
                  />
                  <span>{label}</span>
                </label>
              ))}
            </div>
            <div className="modal-actions">
              <button type="button" className="button outline" onClick={() => setPermTarget(null)}>إلغاء</button>
              <button type="submit" className="button primary" disabled={busy}>حفظ الصلاحيات</button>
            </div>
          </form>
        </div>
      )}

      {assignTarget && (
        <div className="modal-backdrop" role="dialog" aria-modal="true">
          <form className="modal-card" onSubmit={(e) => { void confirmAssignGroup(e); }}>
            <div className="section-heading" style={{ marginBottom: 0 }}>
              <div>
                <h2>ربط مجموعة بالمدرس</h2>
                <p className="muted">{assignTarget.fullName}</p>
              </div>
              <button type="button" className="icon-button" aria-label="إغلاق" onClick={() => setAssignTarget(null)}><span className="ms" aria-hidden="true">close</span></button>
            </div>
            <label className="field-label">اختار المجموعة
              <select className="input" value={assignGroupId} onChange={(e) => setAssignGroupId(e.target.value)} required>
                {groups.map((g) => (
                  <option key={g.id} value={g.id}>{g.name} ({g.subject || "عام"} · {g.activeEnrollments} طالب)</option>
                ))}
              </select>
            </label>
            <div className="modal-actions">
              <button type="button" className="button outline" onClick={() => setAssignTarget(null)}>إلغاء</button>
              <button type="submit" className="button primary" disabled={busy || !assignGroupId}>ربط المجموعة</button>
            </div>
          </form>
        </div>
      )}

      {settleTarget && (() => {
        const tGroups = groupCountsByTeacher[settleTarget.userId]?.groups || [];
        const pct = Math.max(0, Math.min(100, Number(commissionPct) || 0));
        const breakdown = tGroups.map((g) => {
          const gross = (g.activeEnrollments || 0) * (g.monthlyFee || 0);
          return { name: g.name, subject: g.subject, students: g.activeEnrollments || 0, monthlyFee: g.monthlyFee || 0, gross };
        });
        const grossTotal = breakdown.reduce((s, r) => s + r.gross, 0);
        const centerShare = Math.round((grossTotal * pct) / 100);
        const teacherNet = grossTotal - centerShare;
        return (
          <div className="modal-backdrop" role="dialog" aria-modal="true">
            <div className="modal-card modal-wide">
              <div className="section-heading" style={{ marginBottom: 0 }}>
                <div>
                  <h2>كشف حساب وتسوية المدرس</h2>
                  <p className="muted">{settleTarget.fullName} · {tGroups.length} مجموعات</p>
                </div>
                <button type="button" className="icon-button" aria-label="إغلاق" onClick={() => setSettleTarget(null)}><span className="ms" aria-hidden="true">close</span></button>
              </div>
              <label className="field-label">
                نسبة السنتر (%)
                <input className="input" type="number" min="0" max="100" value={commissionPct} onChange={(e) => setCommissionPct(e.target.value)} />
              </label>
              <div className="summary-strip" style={{ marginBottom: 0 }}>
                <div className="stat-chip"><b>{grossTotal.toLocaleString("ar-EG")} ج.م</b><span>إجمالي المجموعات</span></div>
                <div className="stat-chip"><b>{centerShare.toLocaleString("ar-EG")} ج.م</b><span>حصة السنتر ({pct}%)</span></div>
                <div className="stat-chip"><b>{teacherNet.toLocaleString("ar-EG")} ج.م</b><span>صافي مستحقات المدرس</span></div>
              </div>
              <div className="table-scroll">
                <table>
                  <thead><tr><th>المجموعة</th><th>الطلاب</th><th>الاشتراك</th><th>الإجمالي</th></tr></thead>
                  <tbody>
                    {breakdown.length ? breakdown.map((row) => (
                      <tr key={row.name}>
                        <td><b>{row.name}</b></td>
                        <td>{row.students}</td>
                        <td>{row.monthlyFee} ج.م</td>
                        <td><b>{row.gross.toLocaleString("ar-EG")} ج.م</b></td>
                      </tr>
                    )) : <tr><td colSpan={4}>لا توجد مجموعات مسندة لهذا المدرس بعد.</td></tr>}
                  </tbody>
                </table>
              </div>
              <div className="modal-actions">
                <button type="button" className="button outline" onClick={() => setSettleTarget(null)}>إغلاق</button>
                <button
                  type="button"
                  className="button primary"
                  onClick={() => {
                    const ok = printTeacherSettlementSlip({
                      teacherName: settleTarget.fullName,
                      teacherEmail: settleTarget.email,
                      tenantName: user?.tenantName || "EduCore",
                      commissionPct: pct,
                      groups: breakdown,
                      grossTotal,
                      centerShare,
                      teacherNet,
                    });
                    if (!ok) setError("المتصفح منع نافذة الطباعة.");
                  }}
                >
                  طباعة كشف التسوية
                </button>
              </div>
            </div>
          </div>
        );
      })()}
    </div>
  );
}
