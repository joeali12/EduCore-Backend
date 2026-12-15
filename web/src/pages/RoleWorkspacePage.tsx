import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { PageHeader } from "../components/PageHeader";
import { useWorkspaceTabsOptional } from "../contexts/WorkspaceTabsContext";
import { useAuth } from "../contexts/AuthContext";
import { navigation } from "../data/navigation";
import type { Role } from "../types";
import { academicService, financeService, learningService } from "../services";
import type {
  Announcement, Assignment, AssignmentSubmission, ClassSession,
  Expense, FileObject, GroupAnalysis, GroupRecord, Invoice, StudentRecord,
} from "../services/api-types";
import { printBrandedReceipt } from "../lib/exam-export";
import { fuzzyMatch, qrImageUrl } from "../lib/fuzzy";

const copy: Record<string, { description: string; action: string }> = {
  groups: { description: "الصفوف والمجموعات وطلاب كل مجموعة وتسجيل الحضور.", action: "إضافة مجموعة" },
  collection: { description: "ابحث عن الطالب وحصّل المصروفات بسهولة.", action: "تحصيل" },
  content: { description: "ارفع المذكرات والفيديوهات التعليمية للمجموعة.", action: "رفع ملف" },
  announcements: { description: "إعلانات المجموعة.", action: "إعلان جديد" },
  exams: { description: "الامتحانات، التصدير Word وPDF، وتصحيح إجابات الطلاب.", action: "إنشاء امتحان" },
  assignments: { description: "واجبات المجموعة وتسليمات الطلاب.", action: "إضافة واجب" },
  videos: { description: "الفيديوهات التعليمية المرفوعة للمجموعة.", action: "عرض" },
  notes: { description: "أرشيف المذكرات والكتب المرفوعة.", action: "استعراض" },
  journal: { description: "الفواتير والمصروفات اليومية وصافي الدخل.", action: "تحديث" },
  parents: { description: "إرسال إشعارات ورسائل واتساب لأولياء الأمور.", action: "رسالة" },
  students: { description: "تسجيل الطلاب، تحديد المصروف المتفق عليه، وإصدار الدعوات والنقل.", action: "إضافة طالب" },
};

function activationHref(url?: string | null) {
  if (!url) return "";
  if (url.startsWith("http")) return url;
  return `${window.location.origin}${url.startsWith("/") ? url : `/${url}`}`;
}

function normalizeEgyptPhone(raw?: string | null) {
  const digits = (raw || "").replace(/\D/g, "");
  return digits.startsWith("01") && digits.length === 11 ? `2${digits}` : digits;
}

function whatsAppInviteHref(student: StudentRecord) {
  const href = activationHref(student.activationUrl);
  const message = `أهلًا يا ${student.fullName}، ده حسابك على EduCore:\nاسم المستخدم: ${student.studentCode}\nرابط التفعيل: ${href}`;
  const normalized = normalizeEgyptPhone(student.phone || student.guardianPhone);
  const base = normalized ? `https://wa.me/${normalized}` : "https://wa.me/";
  return `${base}?text=${encodeURIComponent(message)}`;
}

function formatBytes(bytes: number) {
  if (!bytes || bytes <= 0) return "";
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function RoleWorkspacePage({ role, page, subject }: { role: Role; page: string; subject?: string }) {
  const { user } = useAuth();
  const tabsCtx = useWorkspaceTabsOptional();
  const [notice, setNotice] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);

  const [groups, setGroups] = useState<GroupRecord[]>([]);
  const [students, setStudents] = useState<StudentRecord[]>([]);
  const [invoices, setInvoices] = useState<Invoice[]>([]);
  const [expenses, setExpenses] = useState<Expense[]>([]);

  // Group form state
  const [groupName, setGroupName] = useState("");
  const [groupSubject, setGroupSubject] = useState(subject || "عام");
  const [groupFee, setGroupFee] = useState("200");
  const [groupCapacity, setGroupCapacity] = useState("");

  // Student create form state
  const [studentName, setStudentName] = useState("");
  const [studentPhone, setStudentPhone] = useState("");
  const [studentAgreedFee, setStudentAgreedFee] = useState("");
  const [guardianName, setGuardianName] = useState("");
  const [guardianPhone, setGuardianPhone] = useState("");
  const [studentGroupId, setStudentGroupId] = useState("");
  const [latestStudent, setLatestStudent] = useState<StudentRecord | null>(null);

  // Student edit modal state
  const [editTarget, setEditTarget] = useState<StudentRecord | null>(null);
  const [editName, setEditName] = useState("");
  const [editPhone, setEditPhone] = useState("");
  const [editAgreedFee, setEditAgreedFee] = useState("");
  const [editGuardianName, setEditGuardianName] = useState("");
  const [editGuardianPhone, setEditGuardianPhone] = useState("");

  // Filters & modals
  const [search, setSearch] = useState("");
  const [groupFilter, setGroupFilter] = useState("all");
  const [portalFilter, setPortalFilter] = useState<"all" | "active" | "pending">("all");
  const [collectionFilter, setCollectionFilter] = useState<"all" | "due" | "paid">("all");
  const [journalFilter, setJournalFilter] = useState<"all" | "unpaid" | "partial" | "paid">("all");
  const [transferTarget, setTransferTarget] = useState<StudentRecord | null>(null);
  const [transferToGroupId, setTransferToGroupId] = useState("");
  const [enrollCandidateId, setEnrollCandidateId] = useState("");

  // F6 collection state
  const [f6Query, setF6Query] = useState("");
  const [f6Open, setF6Open] = useState(false);
  const [f6Amount, setF6Amount] = useState("200");
  const [f6Ticket, setF6Ticket] = useState<StudentRecord | null>(null);
  const [f6CollectedReceipt, setF6CollectedReceipt] = useState<{
    receiptNumber: string;
    amount: number;
    student: StudentRecord;
  } | null>(null);
  const f6InputRef = useRef<HTMLInputElement>(null);

  // Group detail & attendance state
  const [openGroupId, setOpenGroupId] = useState<string | null>(null);
  const [groupTab, setGroupTab] = useState<"roster" | "attendance">("roster");
  const [groupRoster, setGroupRoster] = useState<StudentRecord[]>([]);
  const [analysis, setAnalysis] = useState<GroupAnalysis | null>(null);
  const [sessions, setSessions] = useState<ClassSession[]>([]);
  const [selectedSessionId, setSelectedSessionId] = useState("");
  const [attendanceMap, setAttendanceMap] = useState<Record<string, string>>({});
  const [sessionTitle, setSessionTitle] = useState("");

  // Announcements, assignments, files
  const [annTitle, setAnnTitle] = useState("");
  const [annBody, setAnnBody] = useState("");
  const [announcements, setAnnouncements] = useState<Announcement[]>([]);
  const [assignmentTitle, setAssignmentTitle] = useState("");
  const [assignmentBody, setAssignmentBody] = useState("");
  const [assignments, setAssignments] = useState<Assignment[]>([]);
  const [selectedAssignmentId, setSelectedAssignmentId] = useState("");
  const [submissions, setSubmissions] = useState<AssignmentSubmission[]>([]);
  const [archive, setArchive] = useState<FileObject[]>([]);
  const [uploadPulse, setUploadPulse] = useState(false);
  const [homeworkNotes, setHomeworkNotes] = useState("");

  // Expenses form (journal)
  const [expCategory, setExpCategory] = useState("إيجار / مرافق");
  const [expVendor, setExpVendor] = useState("");
  const [expAmount, setExpAmount] = useState("");
  const [expNotes, setExpNotes] = useState("");

  // Parent notifications form
  const [parentTargetStudentId, setParentTargetStudentId] = useState("");
  const [parentSubject, setParentSubject] = useState("تذكير من المركز");
  const [parentMessage, setParentMessage] = useState("");

  const item = navigation[role].find((entry) => entry.id === page);
  const pageCopy = copy[page] || { description: "مساحة العمل.", action: "إضافة" };
  const title = item?.label || "مساحة العمل";
  const studentView = role === "student";
  const canManageStudents = role === "admin" || role === "secretary" || role === "solo";
  const canCollect = role === "admin" || role === "secretary" || role === "solo";

  const refresh = async () => {
    const canReadFinance = role === "admin" || role === "solo" || role === "secretary";
    const [g, s, inv, exp] = await Promise.all([
      academicService.groups(undefined, 50).catch(() => ({ items: [] as GroupRecord[] })),
      academicService.students(undefined, 200).catch(() => ({ items: [] as StudentRecord[] })),
      canReadFinance ? financeService.invoices(undefined, 100).catch(() => ({ items: [] as Invoice[] })) : Promise.resolve({ items: [] as Invoice[] }),
      page === "journal" ? financeService.expenses(undefined, 50).catch(() => ({ items: [] as Expense[] })) : Promise.resolve({ items: [] as Expense[] }),
    ]);
    setGroups(g.items);
    setStudents(s.items);
    setInvoices(inv.items);
    setExpenses(exp.items);

    const defaultGroup = g.items[0];
    if (!studentGroupId && defaultGroup) {
      setStudentGroupId(defaultGroup.id);
      if (!studentAgreedFee) setStudentAgreedFee(String(defaultGroup.monthlyFee ?? 200));
    }
    if (!parentTargetStudentId && s.items[0]) {
      setParentTargetStudentId(s.items[0].id);
    }

    const groupId = openGroupId || defaultGroup?.id;
    if (groupId) {
      const [anns, homeworks, files, analysisRow, rosterPage, submitted, sessList] = await Promise.all([
        academicService.announcements(groupId).catch(() => [] as Announcement[]),
        academicService.assignments(groupId).catch(() => [] as Assignment[]),
        learningService.listFiles(groupId).catch(() => [] as FileObject[]),
        page === "groups" && !studentView ? academicService.groupAnalysis(groupId).catch(() => null) : Promise.resolve(null),
        page === "groups" && !studentView ? academicService.groupStudents(groupId, undefined, 100).catch(() => ({ items: [] as StudentRecord[] })) : Promise.resolve({ items: [] as StudentRecord[] }),
        academicService.submissions(groupId).catch(() => [] as AssignmentSubmission[]),
        page === "groups" && !studentView ? academicService.groupSessions(groupId).catch(() => [] as ClassSession[]) : Promise.resolve([] as ClassSession[]),
      ]);
      setAnnouncements(anns);
      setAssignments(homeworks);
      setArchive(files);
      setAnalysis(analysisRow);
      setGroupRoster(rosterPage.items);
      setSubmissions(submitted);
      setSessions(sessList);
      if (sessList[0] && !sessList.some((x) => x.id === selectedSessionId)) {
        setSelectedSessionId(sessList[0].id);
      }
      if (homeworks.length && !homeworks.some((hw) => hw.id === selectedAssignmentId)) {
        const submittedIds = new Set(submitted.map((sub) => sub.assignmentId));
        const nextOpen = homeworks.find((hw) => !submittedIds.has(hw.id)) || homeworks[0];
        setSelectedAssignmentId(nextOpen.id);
      }
    }
  };

  useEffect(() => {
    refresh().catch((cause) => setError(cause instanceof Error ? cause.message : "تعذر التحميل"));
  }, [page, openGroupId]);

  useEffect(() => {
    if (page !== "groups" || !selectedSessionId || studentView) return;
    academicService.attendanceForSession(selectedSessionId)
      .then((rows) => {
        const map: Record<string, string> = {};
        for (const r of rows) map[r.studentId] = r.status;
        setAttendanceMap(map);
      })
      .catch(() => setAttendanceMap({}));
  }, [page, selectedSessionId, studentView]);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "F6" && canCollect) {
        event.preventDefault();
        setF6Open(true);
        setF6CollectedReceipt(null);
      }
      if (event.key === "Escape") {
        setF6Open(false);
        setF6Ticket(null);
        setF6CollectedReceipt(null);
        setTransferTarget(null);
        setEditTarget(null);
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [canCollect]);

  useEffect(() => {
    if (f6Open && !f6Ticket && !f6CollectedReceipt) f6InputRef.current?.focus();
  }, [f6Open, f6Ticket, f6CollectedReceipt]);

  const dueByStudent = useMemo(() => {
    const map: Record<string, number> = {};
    for (const invoice of invoices) {
      if (invoice.studentId && invoice.balance > 0) map[invoice.studentId] = (map[invoice.studentId] || 0) + invoice.balance;
    }
    return map;
  }, [invoices]);

  const filteredStudents = useMemo(() => {
    return students.filter((row) => {
      if (!fuzzyMatch(search, row.fullName, row.studentCode, row.phone, row.guardianName, row.groupName)) return false;
      if (groupFilter === "none" && row.groupId) return false;
      if (groupFilter !== "all" && groupFilter !== "none" && row.groupId !== groupFilter) return false;
      if (portalFilter === "active" && !row.portalActive) return false;
      if (portalFilter === "pending" && row.portalActive) return false;
      if (page === "collection") {
        const due = dueByStudent[row.id] || 0;
        if (collectionFilter === "due" && due <= 0) return false;
        if (collectionFilter === "paid" && due > 0) return false;
      }
      return true;
    });
  }, [students, search, groupFilter, portalFilter, page, collectionFilter, dueByStudent]);

  const overlayStudents = useMemo(() => {
    return students.filter((row) => fuzzyMatch(f6Query, row.fullName, row.studentCode, row.phone, row.guardianName));
  }, [students, f6Query]);

  const filteredInvoices = useMemo(() => {
    return invoices.filter((inv) => {
      if (journalFilter === "unpaid") return inv.paidAmount <= 0 && inv.balance > 0;
      if (journalFilter === "partial") return inv.paidAmount > 0 && inv.balance > 0;
      if (journalFilter === "paid") return inv.balance <= 0;
      return true;
    });
  }, [invoices, journalFilter]);

  const collectionStats = useMemo(() => {
    let withDue = 0;
    let totalDue = 0;
    for (const s of students) {
      const due = dueByStudent[s.id] || 0;
      if (due > 0) { withDue += 1; totalDue += due; }
    }
    return { total: students.length, withDue, paid: Math.max(0, students.length - withDue), totalDue };
  }, [students, dueByStudent]);

  const unenrolledCandidates = useMemo(() => {
    const enrolledIds = new Set(groupRoster.map((s) => s.id));
    return students.filter((s) => !enrolledIds.has(s.id));
  }, [students, groupRoster]);

  const visibleArchive = useMemo(() => {
    if (page === "videos") return archive.filter((f) => f.contentType.startsWith("video/"));
    if (page === "notes") return archive.filter((f) => !f.contentType.startsWith("video/"));
    return archive;
  }, [archive, page]);

  const run = async (fn: () => Promise<void>, ok: string) => {
    setBusy(true); setError(""); setNotice("");
    try { await fn(); if (ok) setNotice(ok); await refresh(); }
    catch (cause) { setError(cause instanceof Error ? cause.message : "فشل التنفيذ"); }
    finally { setBusy(false); }
  };

  const addGroup = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      const parsedFee = Math.max(0, Number(groupFee) || 0);
      const parsedCap = Number(groupCapacity) > 0 ? Math.floor(Number(groupCapacity)) : undefined;
      await academicService.createGroup({
        name: groupName.trim(),
        subject: groupSubject.trim() || "عام",
        monthlyFee: parsedFee,
        capacity: parsedCap,
        academicYear: "2026-2027",
      });
      setGroupName("");
      setGroupCapacity("");
    }, "تمت إضافة المجموعة.");
  };

  const onStudentGroupSelect = (gid: string) => {
    setStudentGroupId(gid);
    const grp = groups.find((g) => g.id === gid);
    if (grp) setStudentAgreedFee(String(grp.monthlyFee ?? 200));
  };

  const addStudent = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      if (!studentGroupId) throw new Error("اختار المجموعة الأول.");
      const feeNum = studentAgreedFee.trim() !== "" ? Math.max(0, Number(studentAgreedFee) || 0) : undefined;
      const created = await academicService.createStudent({
        fullName: studentName.trim(),
        groupId: studentGroupId,
        phone: studentPhone.trim() || undefined,
        agreedFee: feeNum,
        guardianName: guardianName.trim() || undefined,
        guardianPhone: guardianPhone.trim() || undefined,
      });
      setLatestStudent(created);
      setStudentName(""); setStudentPhone(""); setGuardianName(""); setGuardianPhone("");
    }, "تم تسجيل الطالب وإصدار رابط التفعيل.");
  };

  const openEditStudent = (student: StudentRecord) => {
    setEditTarget(student);
    setEditName(student.fullName);
    setEditPhone(student.phone || "");
    setEditAgreedFee(student.agreedFee !== null && student.agreedFee !== undefined ? String(student.agreedFee) : "");
    setEditGuardianName(student.guardianName || "");
    setEditGuardianPhone(student.guardianPhone || "");
  };

  const saveEditStudent = (event: FormEvent) => {
    event.preventDefault();
    if (!editTarget) return;
    run(async () => {
      await academicService.updateStudent(editTarget.id, {
        fullName: editName.trim(),
        phone: editPhone.trim() || undefined,
        agreedFee: editAgreedFee.trim() !== "" ? Math.max(0, Number(editAgreedFee) || 0) : undefined,
        guardianName: editGuardianName.trim() || undefined,
        guardianPhone: editGuardianPhone.trim() || undefined,
      });
      setEditTarget(null);
    }, "تم تحديث بيانات الطالب.");
  };

  const copyInvite = async (student: StudentRecord) => {
    const href = activationHref(student.activationUrl);
    if (!href) return;
    try { await navigator.clipboard.writeText(href); setNotice("تم نسخ رابط التفعيل."); }
    catch { setNotice(href); }
  };

  const reissueInvite = (student: StudentRecord) => {
    run(async () => {
      const updated = await academicService.reissueStudentInvite(student.id);
      setLatestStudent(updated);
      const href = activationHref(updated.activationUrl);
      if (href) {
        try { await navigator.clipboard.writeText(href); } catch { /* ignore */ }
      }
    }, "تم تجديد رابط التفعيل ونسخه للحافظة.");
  };

  const openTransfer = (student: StudentRecord) => {
    setTransferTarget(student);
    const otherGroup = groups.find((g) => g.id !== student.groupId);
    setTransferToGroupId(otherGroup?.id || "");
  };

  const confirmTransfer = (event: FormEvent) => {
    event.preventDefault();
    if (!transferTarget || !transferToGroupId) return;
    const student = transferTarget;
    run(async () => {
      await academicService.transferStudent(student.id, {
        fromGroupId: student.groupId || openGroupId || null,
        toGroupId: transferToGroupId,
      });
      setTransferTarget(null);
    }, `تم نقل ${student.fullName} للمجموعة الجديدة.`);
  };

  const enrollExisting = (event: FormEvent) => {
    event.preventDefault();
    const targetGroupId = openGroupId || groups[0]?.id;
    if (!targetGroupId || !enrollCandidateId) return;
    run(async () => {
      await academicService.enroll(targetGroupId, enrollCandidateId);
      setEnrollCandidateId("");
    }, "تم تسجيل الطالب في المجموعة.");
  };

  const removeFromGroup = (student: StudentRecord) => {
    const targetGroupId = openGroupId || groups[0]?.id;
    if (!targetGroupId) return;
    run(async () => {
      await academicService.unenroll(targetGroupId, student.id);
    }, `تمت إزالة ${student.fullName} من المجموعة.`);
  };

  const startTodaySession = () => {
    const targetGroupId = openGroupId || groups[0]?.id;
    if (!targetGroupId) return;
    const now = new Date();
    const end = new Date(now.getTime() + 90 * 60 * 1000);
    const label = sessionTitle.trim() || `حصة ${new Intl.DateTimeFormat("ar-EG", { dateStyle: "medium" }).format(now)}`;
    run(async () => {
      const created = await academicService.createSession(targetGroupId, {
        title: label,
        startsAt: now.toISOString(),
        endsAt: end.toISOString(),
      });
      setSessionTitle("");
      setSelectedSessionId(created.id);
    }, "تم فتح حصة جديدة لتسجيل الحضور.");
  };

  const markAttendance = (studentId: string, status: "Present" | "Absent" | "Late") => {
    if (!selectedSessionId) return;
    setAttendanceMap((curr) => ({ ...curr, [studentId]: status }));
    academicService.recordAttendance(selectedSessionId, [{ studentId, status }])
      .catch((cause) => setError(cause instanceof Error ? cause.message : "تعذر تسجيل الحضور"));
  };

  const downloadFile = async (fileId: string) => {
    setError("");
    try {
      const ticket = await learningService.downloadTicket(fileId);
      window.open(ticket.downloadUrl, "_blank", "noopener,noreferrer");
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر فتح الملف");
    }
  };

  const onFiles = async (list: FileList | null) => {
    if (!list?.length) return;
    setBusy(true); setUploadPulse(true); setError("");
    try {
      const groupId = studentGroupId || openGroupId || groups[0]?.id;
      if (!groupId) throw new Error("اختر المجموعة المستهدفة أولاً أو أنشئ مجموعة من صفحة المجموعات.");
      for (const file of [...list]) {
        await learningService.uploadFile(file, groupId);
      }
      const files = await learningService.listFiles(groupId).catch(() => [] as FileObject[]);
      setArchive(files);
      setNotice(`تم رفع ${list.length} ملف للمجموعة بنجاح.`);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "فشل رفع الملف");
    } finally { setBusy(false); setTimeout(() => setUploadPulse(false), 700); }
  };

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
    const defaultAmount = student.agreedFee ?? (dueByStudent[student.id] > 0 ? dueByStudent[student.id] : undefined) ?? group?.monthlyFee ?? 200;
    setF6Ticket(student);
    setF6Open(true);
    setF6CollectedReceipt(null);
    setF6Amount(String(Math.max(1, defaultAmount)));
  };

  const collectTicket = () => {
    if (!f6Ticket) return;
    const student = f6Ticket;
    const group = groupForStudent(student);
    const amountNum = Math.max(1, Number(f6Amount) || 1);
    const subjectName = group?.subject || subject || user?.subject || "عام";
    const collectorName = user?.name || "الإدارة";
    run(async () => {
      await financeService.collectF6(student.id, amountNum, {
        groupId: group?.id || student.groupId || undefined,
        billingKind: "Monthly",
        notes: `تحصيل | ${subjectName} | ${collectorName}`,
      });
      const receiptNumber = `RC-${Date.now().toString().slice(-6)}`;
      setF6Ticket(null);
      setF6CollectedReceipt({ receiptNumber, amount: amountNum, student });
    }, "");
  };

  const handlePrintF6ReceiptAndClose = () => {
    if (!f6CollectedReceipt) return;
    const { receiptNumber, amount, student } = f6CollectedReceipt;
    const group = groupForStudent(student);
    printBrandedReceipt({
      receiptNumber,
      studentName: student.fullName,
      studentCode: student.studentCode,
      studentPhone: student.phone,
      groupName: group?.name || student.groupName,
      subjectName: group?.subject || subject || user?.subject || "عام",
      collectorName: user?.name || "الإدارة",
      tenantName: user?.tenantName || "EduCore",
      amount,
      qrPayload: student.qrPayload,
    });
    setF6CollectedReceipt(null);
    setF6Open(false);
    setNotice(`تم تحصيل ${amount} ج.م وفتح إيصال ${student.fullName} للطباعة.`);
  };

  const addExpense = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      const amountNum = Math.max(1, Number(expAmount) || 0);
      await financeService.createExpense({
        category: expCategory.trim() || "مصروفات عامة",
        vendor: expVendor.trim() || undefined,
        expenseDate: new Date().toISOString().slice(0, 10),
        amount: amountNum,
        notes: expNotes.trim() || undefined,
      });
      setExpVendor(""); setExpAmount(""); setExpNotes("");
    }, "تم تسجيل المصروف.");
  };

  const sendParentNotification = (event: FormEvent) => {
    event.preventDefault();
    const target = students.find((s) => s.id === parentTargetStudentId);
    if (!target) return;
    const recipient = target.guardianPhone || target.phone || target.guardianEmail;
    if (!recipient) {
      setError("الطالب ده ملوش رقم هاتف أو بريد مسجل.");
      return;
    }
    run(async () => {
      await learningService.notify({
        channel: "WhatsApp",
        recipient,
        template: "parent.notice",
        subject: parentSubject.trim() || "إشعار من السنتر",
        body: parentMessage.trim(),
        studentId: target.id,
      });
      setParentMessage("");
    }, `تم حفظ وإدراج الرسالة لولي أمر ${target.fullName}.`);
  };

  const publishAnnouncement = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      const groupId = studentGroupId || groups[0]?.id;
      if (!groupId) throw new Error("ضيف مجموعة الأول.");
      await academicService.createAnnouncement(groupId, { title: annTitle.trim(), body: annBody.trim() });
      setAnnTitle(""); setAnnBody("");
    }, "تم نشر الإعلان.");
  };

  const addAssignment = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      const groupId = studentGroupId || groups[0]?.id;
      if (!groupId) throw new Error("ضيف مجموعة الأول.");
      await academicService.createAssignment(groupId, { title: assignmentTitle.trim(), instructions: assignmentBody.trim() });
      setAssignmentTitle(""); setAssignmentBody("");
    }, "تمت إضافة الواجب.");
  };

  const submitHomework = (event: FormEvent) => {
    event.preventDefault();
    run(async () => {
      const assignment = assignments.find((hw) => hw.id === selectedAssignmentId) || assignments[0];
      if (!assignment) throw new Error("مفيش واجب مفتوح دلوقتي.");
      const files = (document.getElementById("homework-file") as HTMLInputElement | null)?.files;
      let fileId: string | undefined;
      if (files?.[0]) {
        const ticket = await learningService.uploadFile(files[0], assignment.groupId);
        fileId = ticket.fileId;
      }
      await academicService.submitAssignment(assignment.id, { fileId, notes: homeworkNotes.trim() || undefined });
      setHomeworkNotes("");
    }, "تم تسليم الواجب للمدرس.");
  };

  const openGroup = (groupId: string) => {
    setOpenGroupId(groupId);
    setStudentGroupId(groupId);
  };

  const currentOpenGroup = groups.find((g) => g.id === (openGroupId || groups[0]?.id));
  const submittedAssignmentIds = new Set(submissions.map((s) => s.assignmentId));
  const totalCollectedJournal = invoices.reduce((s, i) => s + i.paidAmount, 0);
  const totalOutstandingJournal = invoices.reduce((s, i) => s + i.balance, 0);
  const totalExpensesJournal = expenses.reduce((s, e) => s + e.amount, 0);

  return (
    <div className="workspace-page">
      <PageHeader
        title={title}
        description={pageCopy.description}
      />
      {notice && <div className="inline-notice" role="status">{notice}</div>}
      {error && <div className="inline-notice error-notice" role="alert">{error}</div>}
      {busy && <div className="inline-notice">{uploadPulse ? "جاري رفع الملف…" : "جاري التنفيذ…"}</div>}

      {page === "groups" && <>
        {canManageStudents && <form className="card stack-form" onSubmit={addGroup}>
          <div className="form-pair">
            <label className="field-label">اسم المجموعة<input className="input" value={groupName} onChange={(event) => setGroupName(event.target.value)} placeholder="مثال: فيزياء ٣ث — أ" required /></label>
            <label className="field-label">المادة<input className="input" value={groupSubject} onChange={(event) => setGroupSubject(event.target.value)} /></label>
          </div>
          <div className="form-pair">
            <label className="field-label">المصروف الشهري (ج.م)<input className="input" type="number" min="0" value={groupFee} onChange={(event) => setGroupFee(event.target.value)} /></label>
            <label className="field-label">السعة القصوى (اختياري)<input className="input" type="number" min="1" value={groupCapacity} onChange={(event) => setGroupCapacity(event.target.value)} placeholder="بدون حد" /></label>
          </div>
          <button className="button primary" type="submit" disabled={busy}>إضافة مجموعة</button>
        </form>}

        <div className="data-grid">{groups.length ? groups.map((group) => (
          <article className={"card group-card" + ((openGroupId || groups[0]?.id) === group.id ? " selected" : "")} key={group.id} onClick={() => { if (tabsCtx) tabsCtx.openGroupTab({ id: group.id, name: group.name }); else openGroup(group.id); }} style={{ cursor: "pointer" }}>
            <div className="group-top"><span className="group-icon ms" aria-hidden="true">groups</span><span className="status status-dark">{group.status}</span></div>
            <h2>{group.name}</h2>
            <p className="muted">{group.subject || "عام"} · {group.academicYear}</p>
            <div className="group-meta">
              <span>{group.activeEnrollments}{group.capacity ? ` / ${group.capacity}` : ""} طالب</span>
              <span>{group.monthlyFee} ج.م</span>
            </div>
            <button type="button" className="text-button" onClick={(e) => { e.stopPropagation(); if (tabsCtx) tabsCtx.openGroupTab({ id: group.id, name: group.name }); else openGroup(group.id); }}>
              <span>فتح صفحة المجموعة الكاملة</span>
              <span className="ms" aria-hidden="true">arrow_back</span>
            </button>
          </article>
        )) : <section className="card empty-workspace"><h2>مفيش مجموعات</h2><p>ضيف أول مجموعة عشان الطلاب والامتحانات يرتبطوا بيها.</p></section>}</div>

        {analysis && !studentView && <section className="card"><div className="section-heading"><div><h2>تحليل {analysis.name}</h2><p className="muted">{analysis.subject || "عام"}</p></div></div>
          <div className="summary-strip">
            <div className="stat-chip"><b>{analysis.activeStudents}</b><span>طلاب نشطين</span></div>
            <div className="stat-chip"><b>{analysis.examsCount}</b><span>امتحانات</span></div>
            <div className="stat-chip"><b>{analysis.assignmentsCount}</b><span>واجبات</span></div>
            <div className="stat-chip"><b>{analysis.announcementsCount}</b><span>إعلانات</span></div>
            <div className="stat-chip"><b>{analysis.pendingSubmissions}</b><span>تسليمات متبقية</span></div>
            <div className="stat-chip"><b>{analysis.outstandingTotal} ج.م</b><span>مستحق على المجموعة</span></div>
          </div>
        </section>}

        {!studentView && currentOpenGroup && <section className="card table-card">
          <div className="section-heading">
            <div><h2>إدارة مجموعة: {currentOpenGroup.name}</h2><p className="muted">{groupRoster.length} طالب مسجل · {sessions.length} حصص</p></div>
            <div className="filter-pills">
              <button type="button" className={"pill-btn" + (groupTab === "roster" ? " active" : "")} onClick={() => setGroupTab("roster")}>الطلاب والنقل</button>
              <button type="button" className={"pill-btn" + (groupTab === "attendance" ? " active" : "")} onClick={() => setGroupTab("attendance")}>الحضور والغياب</button>
            </div>
          </div>

          {groupTab === "roster" ? (
            <>
              {canManageStudents && unenrolledCandidates.length > 0 && (
                <form onSubmit={enrollExisting} style={{ display: "flex", gap: "8px", alignItems: "center", flexWrap: "wrap", padding: "0 21px 12px" }}>
                  <select className="input" style={{ maxWidth: "280px", minHeight: "38px" }} value={enrollCandidateId} onChange={(e) => setEnrollCandidateId(e.target.value)}>
                    <option value="">إضافة طالب مسجّل…</option>
                    {unenrolledCandidates.map((s) => <option key={s.id} value={s.id}>{s.fullName} ({s.studentCode})</option>)}
                  </select>
                  <button className="button secondary compact" type="submit" disabled={busy || !enrollCandidateId}>تسجيل في المجموعة</button>
                </form>
              )}
              <div className="table-scroll"><table><thead><tr><th>الطالب</th><th>الكود</th><th>الحالة</th><th>إجراءات</th></tr></thead>
                <tbody>{groupRoster.length ? groupRoster.map((row) => (
                  <tr key={row.id}>
                    <td><b>{row.fullName}</b>{row.phone && <span className="sub-cell" dir="ltr">{row.phone}</span>}</td>
                    <td dir="ltr">{row.studentCode}</td>
                    <td><span className={"status " + (row.portalActive ? "status-ok" : "status-warn")}>{row.portalActive ? "مفعّل" : "بانتظار التفعيل"}</span></td>
                    <td><div className="row-actions">
                      {canManageStudents && <button className="button outline compact" type="button" onClick={() => openTransfer(row)}>نقل لمجموعة</button>}
                      {canManageStudents && <button className="text-button" type="button" onClick={() => removeFromGroup(row)}>إزالة</button>}
                    </div></td>
                  </tr>
                )) : <tr><td colSpan={4}>مفيش طلاب مسجلين في المجموعة دي لسه.</td></tr>}</tbody>
              </table></div>
            </>
          ) : (
            <div style={{ padding: "0 21px 18px", display: "grid", gap: "12px" }}>
              <div className="filter-toolbar" style={{ marginBottom: 0 }}>
                <label className="field-label">الحصة
                  <select className="input" value={selectedSessionId} onChange={(e) => setSelectedSessionId(e.target.value)}>
                    {sessions.length === 0 && <option value="">لا توجد حصص مسجلة بعد</option>}
                    {sessions.map((s) => (
                      <option key={s.id} value={s.id}>{s.title} ({new Intl.DateTimeFormat("ar-EG", { dateStyle: "short" }).format(new Date(s.startsAt))})</option>
                    ))}
                  </select>
                </label>
                <label className="field-label">حصة جديدة<input className="input" value={sessionTitle} onChange={(e) => setSessionTitle(e.target.value)} placeholder="مثال: مراجعة الباب الأول" /></label>
                <button type="button" className="button primary compact" disabled={busy} onClick={startTodaySession}>فتح حصة اليوم</button>
              </div>
              {selectedSessionId && groupRoster.length > 0 ? (
                <div className="table-scroll"><table><thead><tr><th>الطالب</th><th>الكود</th><th>تسجيل الحضور</th></tr></thead>
                  <tbody>{groupRoster.map((row) => {
                    const st = attendanceMap[row.id] || "";
                    return (
                      <tr key={row.id}>
                        <td><b>{row.fullName}</b></td>
                        <td dir="ltr">{row.studentCode}</td>
                        <td>
                          <div className="filter-pills">
                            {([["Present", "حاضر"], ["Absent", "غائب"], ["Late", "متأخر"]] as const).map(([code, lbl]) => (
                              <button key={code} type="button" className={"pill-btn" + (st === code ? " active" : "")} onClick={() => markAttendance(row.id, code)}>
                                {lbl}
                              </button>
                            ))}
                          </div>
                        </td>
                      </tr>
                    );
                  })}</tbody>
                </table></div>
              ) : (
                <p className="muted">افتح حصة اليوم لتسجيل حضور الطلاب مباشرة.</p>
              )}
            </div>
          )}
        </section>}
      </>}

      {(page === "collection" || page === "students") && <>
        {page === "students" && canManageStudents && <form className="card stack-form" onSubmit={addStudent}>
          <div className="form-pair">
            <label className="field-label">اسم الطالب<input className="input" value={studentName} onChange={(event) => setStudentName(event.target.value)} placeholder="الاسم ثلاثي" required /></label>
            <label className="field-label">المجموعة
              <select className="input" value={studentGroupId} onChange={(event) => onStudentGroupSelect(event.target.value)} required>
                {groups.map((group) => <option value={group.id} key={group.id}>{group.name} ({group.activeEnrollments}{group.capacity ? `/${group.capacity}` : ""} طالب · {group.monthlyFee} ج.م)</option>)}
              </select>
            </label>
          </div>
          <div className="form-pair">
            <label className="field-label">تليفون الطالب<input className="input" value={studentPhone} onChange={(event) => setStudentPhone(event.target.value)} placeholder="010..." dir="ltr" /></label>
            <label className="field-label">المبلغ المتفق عليه للطالب (ج.م)
              <input className="input" type="number" min="0" value={studentAgreedFee} onChange={(event) => setStudentAgreedFee(event.target.value)} placeholder="يُملأ تلقائيًا من المجموعة" />
            </label>
          </div>
          <div className="form-pair">
            <label className="field-label">اسم ولي الأمر (اختياري)<input className="input" value={guardianName} onChange={(event) => setGuardianName(event.target.value)} placeholder="الاسم" /></label>
            <label className="field-label">تليفون ولي الأمر (اختياري)<input className="input" value={guardianPhone} onChange={(event) => setGuardianPhone(event.target.value)} placeholder="010..." dir="ltr" /></label>
          </div>
          {groups.length === 0 && <p className="muted">ضيف مجموعة الأول من صفحة الصفوف.</p>}
          <button className="button primary" disabled={busy || !groups.length}>إضافة طالب وإصدار الدعوة</button>
        </form>}

        {page === "students" && latestStudent && <section className="card generated-account-card"><div className="section-heading"><div><h2>رابط تفعيل الطالب</h2><p className="muted">ابعت اسم المستخدم والرابط للطالب عشان يعمل كلمة المرور ويدخل فورًا.</p></div><span className="status status-warn">بانتظار التفعيل</span></div>
          <div className="generated-account-details">
            <div><small>الاسم</small><b>{latestStudent.fullName}</b></div>
            <div><small>اسم المستخدم</small><b className="username-value" dir="ltr">{latestStudent.studentCode}</b></div>
            {latestStudent.groupName && <div><small>المجموعة</small><b>{latestStudent.groupName}</b></div>}
            {latestStudent.qrPayload && <div><small>QR</small><img alt="" width={88} height={88} src={qrImageUrl(latestStudent.qrPayload, 88)} /></div>}
          </div>
          <div className="generated-account-actions">
            <button type="button" className="button secondary" onClick={() => { navigator.clipboard.writeText(latestStudent.studentCode).catch(() => undefined); setNotice("اتنسخ اسم المستخدم."); }}>نسخ اسم المستخدم</button>
            {latestStudent.activationUrl && <button type="button" className="button primary" onClick={() => copyInvite(latestStudent)}>نسخ رابط التفعيل</button>}
            {latestStudent.activationUrl && <a className="button whatsapp" href={whatsAppInviteHref(latestStudent)} target="_blank" rel="noreferrer">إرسال واتساب</a>}
            {latestStudent.activationUrl && <a className="button outline" href={activationHref(latestStudent.activationUrl)} target="_blank" rel="noreferrer">فتح صفحة التفعيل</a>}
          </div>
        </section>}

        {page === "collection" && <>
          <div className="summary-strip">
            <div className="stat-chip"><b>{collectionStats.total}</b><span>إجمالي الطلاب</span></div>
            <div className="stat-chip"><b>{collectionStats.withDue}</b><span>عليهم مستحقات</span></div>
            <div className="stat-chip"><b>{collectionStats.paid}</b><span>مسددين</span></div>
            <div className="stat-chip"><b>{collectionStats.totalDue} ج.م</b><span>إجمالي المتبقي</span></div>
          </div>
          <p className="muted">ابحث عن الطالب أو اضغط زر <b>تحصيل</b> قدام أي طالب لفتح الفاتورة وتعديل المبلغ والتحصيل فورًا.</p>
        </>}

        <section className="card table-card">
          <div className="section-heading">
            <div><h2>{page === "collection" ? "حالة التحصيل" : "الطلاب"}</h2><p className="muted">{filteredStudents.length} من {students.length} طالب</p></div>
            {page === "collection" && canCollect && <button className="button secondary" type="button" onClick={() => { setF6Open(true); setF6CollectedReceipt(null); }}>بحث عن طالب</button>}
          </div>
          <div className="filter-toolbar" style={{ paddingInline: "21px" }}>
            <label className="field-label">
              {page === "collection" ? "بحث عن طالب" : "بحث"}
              <input
                className="input"
                value={search}
                onChange={(event) => setSearch(event.target.value)}
                placeholder={page === "collection" ? "ابحث باسم الطالب أو الكود… (اضغط F6 للبحث السريع)" : "اسم، كود، تليفون، أو مجموعة"}
                aria-label="بحث الطلاب"
              />
            </label>
            <label className="field-label">تصفية بالمجموعة
              <select className="input" value={groupFilter} onChange={(e) => setGroupFilter(e.target.value)}>
                <option value="all">كل المجموعات</option>
                {groups.map((g) => <option key={g.id} value={g.id}>{g.name}</option>)}
                <option value="none">بدون مجموعة</option>
              </select>
            </label>
            {page === "students" ? (
              <div className="filter-pills" role="group" aria-label="حالة البوابة">
                <button type="button" className={"pill-btn" + (portalFilter === "all" ? " active" : "")} onClick={() => setPortalFilter("all")}>الكل</button>
                <button type="button" className={"pill-btn" + (portalFilter === "active" ? " active" : "")} onClick={() => setPortalFilter("active")}>مفعّل</button>
                <button type="button" className={"pill-btn" + (portalFilter === "pending" ? " active" : "")} onClick={() => setPortalFilter("pending")}>بانتظار التفعيل</button>
              </div>
            ) : (
              <div className="filter-pills" role="group" aria-label="حالة التحصيل">
                <button type="button" className={"pill-btn" + (collectionFilter === "all" ? " active" : "")} onClick={() => setCollectionFilter("all")}>الكل</button>
                <button type="button" className={"pill-btn" + (collectionFilter === "due" ? " active" : "")} onClick={() => setCollectionFilter("due")}>عليهم مستحقات</button>
                <button type="button" className={"pill-btn" + (collectionFilter === "paid" ? " active" : "")} onClick={() => setCollectionFilter("paid")}>مسددين</button>
              </div>
            )}
          </div>
          <div className="table-scroll"><table><thead><tr><th>الاسم</th><th>اسم المستخدم</th><th>المجموعة</th><th>المصروف المتفق عليه</th><th>الحالة</th><th>إجراء</th></tr></thead>
            <tbody>{filteredStudents.length ? filteredStudents.map((row) => {
              const due = dueByStudent[row.id] || 0;
              const grp = groupForStudent(row);
              const fee = row.agreedFee ?? grp?.monthlyFee ?? 0;
              return <tr key={row.id}>
                <td><b>{row.fullName}</b>{row.phone && <span className="sub-cell" dir="ltr">{row.phone}</span>}</td>
                <td dir="ltr">{row.studentCode}</td>
                <td>{row.groupName ? <span className="status status-dark">{row.groupName}</span> : <span className="muted">بدون مجموعة</span>}</td>
                <td><b>{fee} ج.م</b>{due > 0 && <span className="sub-cell">مستحق: {due} ج.م</span>}</td>
                <td><span className={"status " + (row.portalActive ? "status-ok" : "status-warn")}>{row.portalActive ? "مفعّل" : "بانتظار التفعيل"}</span></td>
                <td><div className="row-actions">
                  {page === "collection" ? (
                    canCollect ? <button className="button primary compact" type="button" onClick={() => openTicket(row)}>تحصيل</button>
                      : <span className={"status " + (due > 0 ? "status-warn" : "status-ok")}>{due > 0 ? "ما دفع" : "دفع"}</span>
                  ) : <>
                    {canManageStudents && <button className="button outline compact" type="button" onClick={() => openEditStudent(row)}>تعديل</button>}
                    {canManageStudents && <button className="button outline compact" type="button" onClick={() => openTransfer(row)}>نقل مجموعة</button>}
                    {canManageStudents && !row.portalActive && <button className="button secondary compact" type="button" onClick={() => reissueInvite(row)}>رابط تفعيل</button>}
                    {canCollect && <button className="text-button" type="button" onClick={() => openTicket(row)}>تحصيل</button>}
                  </>}
                </div></td>
              </tr>;
            }) : <tr><td colSpan={6}>مفيش طلاب مطابقين للبحث.</td></tr>}</tbody>
          </table></div>
        </section>
      </>}

      {(page === "content" || page === "notes" || page === "videos") && <>
        {!studentView && <section className="card upload-card">
          <span className={"upload-icon ms" + (uploadPulse ? " loading-symbol" : "")} aria-hidden="true">{uploadPulse ? "progress_activity" : "cloud_upload"}</span>
          <h2>{uploadPulse ? "الملف بيترفع…" : "ارفع مذكرة أو فيديو"}</h2>
          <p className="muted">الملفات المرفوعة بتظهر للطلاب حسب نوعها (مذكرات أو فيديوهات) وبيستخدمها Volt IQ في الشرح والامتحانات.</p>
          <div className="upload-group-picker">
            <label className="field-label" style={{ flex: 1, textAlign: "start" }}>
              اختر المجموعة المستهدفة
              <select
                className="input"
                value={studentGroupId || openGroupId || groups[0]?.id || ""}
                onChange={(event) => { setStudentGroupId(event.target.value); setOpenGroupId(event.target.value); }}
              >
                {groups.length === 0 ? (
                  <option value="">لا توجد مجموعات متاحة حالياً</option>
                ) : (
                  groups.map((group) => <option value={group.id} key={group.id}>{group.name} ({group.activeEnrollments} طالب)</option>)
                )}
              </select>
            </label>
            {groups.length === 0 && (
              <div className="row-actions" style={{ alignSelf: "flex-end" }}>
                <button type="button" className="button secondary compact" onClick={() => { void refresh(); }}>تحديث المجموعات</button>
                {tabsCtx && <button type="button" className="button primary compact" onClick={() => tabsCtx.openOrFocusTab("groups")}>إنشاء مجموعة</button>}
              </div>
            )}
          </div>
          <label className="upload-zone"><input type="file" accept=".pdf,.docx,.txt,.md,.csv,.mp4,.webm,.mov" multiple onChange={(event) => { void onFiles(event.target.files); event.currentTarget.value = ""; }} /><span className="ms" aria-hidden="true">upload_file</span><b>اسحب الملفات أو اضغط للاختيار</b><small>PDF · DOCX · TXT · MP4</small></label>
        </section>}
        <section className="card">
          <div className="section-heading">
            <div><h2>{page === "videos" ? "فيديوهات الشرح" : page === "notes" ? "المذكرات والكتب" : "أرشيف المجموعة"}</h2><p className="muted">{visibleArchive.length} ملف</p></div>
            {groups.length > 1 && (
              <select className="input" style={{ maxWidth: "240px", minHeight: "38px" }} value={openGroupId || groups[0]?.id || ""} onChange={(e) => { setOpenGroupId(e.target.value); setStudentGroupId(e.target.value); }}>
                {groups.map((g) => <option key={g.id} value={g.id}>{g.name}</option>)}
              </select>
            )}
          </div>
          {visibleArchive.length ? visibleArchive.map((file) => (
            <div className="list-row" key={file.id}>
              <span className="list-avatar ms" aria-hidden="true">{file.contentType.startsWith("video/") ? "play_circle" : "description"}</span>
              <div className="row-copy"><b>{file.fileName}</b><span className="muted">{formatBytes(file.sizeBytes) || "ملف محفوظ"}</span></div>
              <button type="button" className="button outline compact" onClick={() => { void downloadFile(file.id); }}>{file.contentType.startsWith("video/") ? "تشغيل / تحميل" : "فتح / تحميل"}</button>
            </div>
          )) : <div className="empty-state">{page === "videos" ? "مفيش فيديوهات مرفوعة للمجموعة دي لسه." : "مفيش ملفات في الأرشيف."}</div>}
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

      {page === "assignments" && <>
        {studentView ? <form className="card stack-form" onSubmit={submitHomework}>
          {assignments.length > 0 ? <>
            <label className="field-label">اختار الواجب
              <select className="input" value={selectedAssignmentId} onChange={(e) => setSelectedAssignmentId(e.target.value)}>
                {assignments.map((hw) => (
                  <option key={hw.id} value={hw.id}>
                    {hw.title} {submittedAssignmentIds.has(hw.id) ? "(تم التسليم)" : "(مطلوب)"}
                  </option>
                ))}
              </select>
            </label>
            <label className="field-label">ملف الواجب<input id="homework-file" className="input" type="file" /></label>
            <label className="field-label">ملاحظة<textarea className="input textarea" value={homeworkNotes} onChange={(event) => setHomeworkNotes(event.target.value)} /></label>
            <button className="button primary" disabled={busy}>تسليم الواجب</button>
          </> : <p className="muted">مفيش واجبات مفتوحة دلوقتي.</p>}
        </form> : <form className="card stack-form" onSubmit={addAssignment}>
          <label className="field-label">المجموعة<select className="input" value={studentGroupId} onChange={(event) => { setStudentGroupId(event.target.value); setOpenGroupId(event.target.value); }}>{groups.map((group) => <option value={group.id} key={group.id}>{group.name}</option>)}</select></label>
          <label className="field-label">عنوان الواجب<input className="input" value={assignmentTitle} onChange={(event) => setAssignmentTitle(event.target.value)} required /></label>
          <label className="field-label">التعليمات<textarea className="input textarea" value={assignmentBody} onChange={(event) => setAssignmentBody(event.target.value)} required /></label>
          <button className="button primary" disabled={busy}>إضافة واجب</button>
        </form>}
        <section className="card">
          <div className="section-heading"><div><h2>{studentView ? "واجبات مجموعتك" : "تسليمات الطلاب"}</h2></div></div>
          {studentView
            ? (assignments.length ? assignments.map((item) => (
              <div className="list-row" key={item.id}>
                <span className="list-avatar ms" aria-hidden="true">assignment</span>
                <div className="row-copy"><b>{item.title}</b><span className="muted">{item.instructions}</span></div>
                <span className={"status " + (submittedAssignmentIds.has(item.id) ? "status-ok" : "status-warn")}>
                  {submittedAssignmentIds.has(item.id) ? "تم التسليم" : "لم يُسلّم"}
                </span>
              </div>
            )) : <div className="empty-state">مفيش واجبات.</div>)
            : (submissions.length ? submissions.map((item) => (
              <div className="list-row" key={item.id}>
                <span className="list-avatar ms" aria-hidden="true">assignment_turned_in</span>
                <div className="row-copy"><b>{item.studentName}</b><span className="muted">{new Date(item.submittedAt).toLocaleString("ar-EG")}{item.notes ? ` · ${item.notes}` : ""}</span></div>
                {item.fileId && <button type="button" className="button outline compact" onClick={() => { void downloadFile(item.fileId!); }}>تحميل ملف الحل</button>}
              </div>
            )) : <div className="empty-state">لسه مفيش تسليمات.</div>)}
        </section>
      </>}

      {page === "journal" && <>
        <div className="summary-strip">
          <div className="stat-chip"><b>{invoices.length}</b><span>عدد الفواتير</span></div>
          <div className="stat-chip"><b>{totalCollectedJournal} ج.م</b><span>إجمالي المحصّل</span></div>
          <div className="stat-chip"><b>{totalExpensesJournal} ج.م</b><span>المصروفات</span></div>
          <div className="stat-chip"><b>{totalCollectedJournal - totalExpensesJournal} ج.م</b><span>الصافي</span></div>
        </div>
        <section className="card table-card">
          <div className="section-heading">
            <div><h2>الفواتير</h2><p className="muted">{filteredInvoices.length} فاتورة · المتبقي {totalOutstandingJournal} ج.م</p></div>
            <div className="filter-pills">
              <button type="button" className={"pill-btn" + (journalFilter === "all" ? " active" : "")} onClick={() => setJournalFilter("all")}>الكل</button>
              <button type="button" className={"pill-btn" + (journalFilter === "unpaid" ? " active" : "")} onClick={() => setJournalFilter("unpaid")}>غير مدفوعة</button>
              <button type="button" className={"pill-btn" + (journalFilter === "partial" ? " active" : "")} onClick={() => setJournalFilter("partial")}>مدفوعة جزئيًا</button>
              <button type="button" className={"pill-btn" + (journalFilter === "paid" ? " active" : "")} onClick={() => setJournalFilter("paid")}>مدفوعة</button>
            </div>
          </div>
          <div className="table-scroll"><table><thead><tr><th>رقم</th><th>طالب</th><th>الإجمالي</th><th>المدفوع</th><th>المتبقي</th><th>الحالة</th></tr></thead>
            <tbody>{filteredInvoices.length ? filteredInvoices.map((invoice) => (
              <tr key={invoice.id}>
                <td dir="ltr">{invoice.number}</td>
                <td>{invoice.studentName}</td>
                <td>{invoice.totalAmount} ج.م</td>
                <td>{invoice.paidAmount} ج.م</td>
                <td><b>{invoice.balance} ج.م</b></td>
                <td><span className={"status " + (invoice.balance <= 0 ? "status-ok" : "status-warn")}>{invoice.status}</span></td>
              </tr>
            )) : <tr><td colSpan={6}>مفيش فواتير مطابقة.</td></tr>}</tbody>
          </table></div>
        </section>

        <form className="card stack-form" onSubmit={addExpense}>
          <h2>تسجيل مصروف يومي</h2>
          <div className="form-pair">
            <label className="field-label">البند<input className="input" value={expCategory} onChange={(e) => setExpCategory(e.target.value)} required /></label>
            <label className="field-label">المبلغ (ج.م)<input className="input" type="number" min="1" value={expAmount} onChange={(e) => setExpAmount(e.target.value)} required /></label>
          </div>
          <div className="form-pair">
            <label className="field-label">الجهة / المستلم (اختياري)<input className="input" value={expVendor} onChange={(e) => setExpVendor(e.target.value)} /></label>
            <label className="field-label">ملاحظات<input className="input" value={expNotes} onChange={(e) => setExpNotes(e.target.value)} /></label>
          </div>
          <button type="submit" className="button secondary" disabled={busy}>تسجيل المصروف</button>
        </form>

        <section className="card table-card">
          <div className="section-heading"><div><h2>سجل المصروفات</h2><p className="muted">{expenses.length} بند</p></div></div>
          <div className="table-scroll"><table><thead><tr><th>البند</th><th>الجهة</th><th>التاريخ</th><th>المبلغ</th></tr></thead>
            <tbody>{expenses.length ? expenses.map((ex) => (
              <tr key={ex.id}><td><b>{ex.category}</b>{ex.notes && <span className="sub-cell">{ex.notes}</span>}</td><td>{ex.vendor || "—"}</td><td>{ex.expenseDate}</td><td><b>{ex.amount} ج.م</b></td></tr>
            )) : <tr><td colSpan={4}>لا توجد مصروفات مسجلة.</td></tr>}</tbody>
          </table></div>
        </section>
      </>}

      {page === "parents" && (
        <form className="card stack-form" onSubmit={sendParentNotification}>
          <div className="section-heading" style={{ marginBottom: 0 }}>
            <div><h2>التواصل مع أولياء الأمور</h2><p className="muted">أرسل رسالة مسجلة على النظام أو افتحها مباشرة عبر واتساب.</p></div>
          </div>
          <div className="form-pair">
            <label className="field-label">اختار الطالب
              <select className="input" value={parentTargetStudentId} onChange={(e) => setParentTargetStudentId(e.target.value)}>
                {students.map((s) => <option key={s.id} value={s.id}>{s.fullName} ({s.guardianPhone || s.phone || "بدون رقم"})</option>)}
              </select>
            </label>
            <label className="field-label">الموضوع
              <input className="input" value={parentSubject} onChange={(e) => setParentSubject(e.target.value)} required />
            </label>
          </div>
          <div className="filter-pills">
            <button type="button" className="pill-btn" onClick={() => setParentMessage("ولي أمرنا الفاضل، نذكّركم بسداد مصروفات الشهر الجاري. شكرًا لتعاونكم.")}>قالب تذكير مصروفات</button>
            <button type="button" className="pill-btn" onClick={() => setParentMessage("ولي أمرنا الفاضل، تغيّب الطالب عن حصة اليوم، يرجى المتابعة معنا.")}>قالب تنبيه غياب</button>
            <button type="button" className="pill-btn" onClick={() => setParentMessage("ولي أمرنا الفاضل، تم نشر امتحان جديد على منصة EduCore، يرجى تشجيع الطالب على الحل.")}>قالب امتحان جديد</button>
          </div>
          <label className="field-label">نص الرسالة
            <textarea className="input textarea" value={parentMessage} onChange={(e) => setParentMessage(e.target.value)} required placeholder="اكتب الرسالة الموجهة لولي الأمر…" />
          </label>
          <div className="row-actions">
            <button type="submit" className="button primary" disabled={busy || !parentTargetStudentId || !parentMessage.trim()}>حفظ وإرسال عبر النظام</button>
            {(() => {
              const target = students.find((s) => s.id === parentTargetStudentId);
              const digits = normalizeEgyptPhone(target?.guardianPhone || target?.phone);
              return (
                <a
                  className="button whatsapp"
                  href={`https://wa.me/${digits}?text=${encodeURIComponent(parentMessage || parentSubject)}`}
                  target="_blank"
                  rel="noreferrer"
                >
                  إرسال واتساب مباشر
                </a>
              );
            })()}
          </div>
        </form>
      )}

      {editTarget && (
        <div className="modal-backdrop" role="dialog" aria-modal="true">
          <form className="modal-card" onSubmit={saveEditStudent}>
            <div className="section-heading" style={{ marginBottom: 0 }}>
              <div><h2>تعديل بيانات الطالب</h2><p className="muted" dir="ltr">{editTarget.studentCode}</p></div>
              <button type="button" className="icon-button" aria-label="إغلاق" onClick={() => setEditTarget(null)}><span className="ms" aria-hidden="true">close</span></button>
            </div>
            <label className="field-label">اسم الطالب<input className="input" value={editName} onChange={(e) => setEditName(e.target.value)} required /></label>
            <div className="form-pair">
              <label className="field-label">تليفون الطالب<input className="input" value={editPhone} onChange={(e) => setEditPhone(e.target.value)} dir="ltr" /></label>
              <label className="field-label">المبلغ المتفق عليه (ج.م)<input className="input" type="number" min="0" value={editAgreedFee} onChange={(e) => setEditAgreedFee(e.target.value)} /></label>
            </div>
            <div className="form-pair">
              <label className="field-label">اسم ولي الأمر<input className="input" value={editGuardianName} onChange={(e) => setEditGuardianName(e.target.value)} /></label>
              <label className="field-label">تليفون ولي الأمر<input className="input" value={editGuardianPhone} onChange={(e) => setEditGuardianPhone(e.target.value)} dir="ltr" /></label>
            </div>
            <div className="modal-actions">
              <button type="button" className="button outline" onClick={() => setEditTarget(null)}>إلغاء</button>
              <button type="submit" className="button primary" disabled={busy}>حفظ التعديلات</button>
            </div>
          </form>
        </div>
      )}

      {transferTarget && <div className="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="transfer-title">
        <form className="modal-card" onSubmit={confirmTransfer}>
          <div className="section-heading" style={{ marginBottom: 0 }}>
            <div><h2 id="transfer-title">نقل طالب بين المجموعات</h2><p className="muted">{transferTarget.fullName} ({transferTarget.studentCode})</p></div>
            <button type="button" className="icon-button" aria-label="إغلاق" onClick={() => setTransferTarget(null)}><span className="ms" aria-hidden="true">close</span></button>
          </div>
          <p className="muted">المجموعة الحالية: <b>{transferTarget.groupName || "بدون مجموعة"}</b></p>
          <label className="field-label">المجموعة الجديدة
            <select className="input" value={transferToGroupId} onChange={(e) => setTransferToGroupId(e.target.value)} required>
              <option value="">اختار المجموعة الجديدة…</option>
              {groups.filter((g) => g.id !== transferTarget.groupId).map((g) => (
                <option key={g.id} value={g.id}>{g.name} ({g.activeEnrollments}{g.capacity ? `/${g.capacity}` : ""} طالب · {g.monthlyFee} ج.م)</option>
              ))}
            </select>
          </label>
          <div className="modal-actions">
            <button type="button" className="button outline" onClick={() => setTransferTarget(null)}>إلغاء</button>
            <button type="submit" className="button primary" disabled={busy || !transferToGroupId}>تأكيد النقل</button>
          </div>
        </form>
      </div>}

      {f6Open && <div className="f6-overlay" role="dialog" aria-modal="true" aria-labelledby="f6-title">
        <button className="f6-backdrop" type="button" aria-label="إغلاق البحث" onClick={() => { setF6Open(false); setF6Ticket(null); setF6CollectedReceipt(null); }} />
        <div
          className={"f6-panel" + (f6Ticket || f6CollectedReceipt ? " is-ticket" : "")}
          dir="rtl"
          onKeyDown={(event) => {
            if (event.key !== "Enter" || event.nativeEvent.isComposing || f6Ticket || f6CollectedReceipt) return;
            const first = overlayStudents[0];
            if (!first) return;
            event.preventDefault();
            openTicket(first);
          }}
        >
          {f6CollectedReceipt ? (
            <section className="card f6-done-card">
              <span className="success-mark ms" aria-hidden="true">check_circle</span>
              <h2>تم التحصيل بنجاح</h2>
              <p className="muted">
                الطالب: <b>{f6CollectedReceipt.student.fullName}</b> · المبلغ: <b>{f6CollectedReceipt.amount} ج.م</b>
              </p>
              <div className="generated-account-actions" style={{ justifyContent: "center" }}>
                <button className="button primary" type="button" onClick={handlePrintF6ReceiptAndClose}>
                  <span className="ms" aria-hidden="true">print</span> طباعة الإيصال
                </button>
                <button className="button outline" type="button" onClick={() => { setF6CollectedReceipt(null); setF6Open(false); }}>
                  إغلاق
                </button>
              </div>
            </section>
          ) : f6Ticket ? (() => {
            const group = groupForStudent(f6Ticket);
            const subjectName = group?.subject || subject || user?.subject || "عام";
            const teacherName = user?.name || "الإدارة";
            const today = new Intl.DateTimeFormat("ar-EG", { dateStyle: "medium" }).format(new Date());
            const paid = paidThisMonth(f6Ticket.id);
            const due = dueByStudent[f6Ticket.id] || 0;
            return <>
              <header className="f6-mast">
                <div className="f6-mast-copy">
                  <span className="f6-kicker">فاتورة تحصيل</span>
                  <h2 id="f6-title">{f6Ticket.fullName}</h2>
                </div>
                <button className="f6-close" type="button" onClick={() => setF6Ticket(null)} aria-label="رجوع للبحث">
                  <span className="ms" aria-hidden="true">arrow_forward</span>
                </button>
              </header>
              <article className="f6-receipt">
                <span className="f6-watermark" aria-hidden="true">EduCore</span>
                <div className="f6-receipt-head">
                  <b>إيصال EduCore</b>
                  <span>{today}</span>
                </div>
                <dl className="f6-receipt-meta">
                  <div><dt>الطالب</dt><dd>{f6Ticket.fullName}</dd></div>
                  <div><dt>اسم المستخدم</dt><dd dir="ltr">{f6Ticket.studentCode}</dd></div>
                  <div><dt>المادة</dt><dd>{subjectName}</dd></div>
                  <div><dt>المسؤول</dt><dd>{teacherName}</dd></div>
                  <div><dt>المجموعة</dt><dd>{group?.name || f6Ticket.groupName || "—"}</dd></div>
                  <div><dt>التليفون</dt><dd dir="ltr">{f6Ticket.phone || "—"}</dd></div>
                  <div><dt>محصّل الشهر</dt><dd>{paid} ج.م</dd></div>
                  <div><dt>المستحق</dt><dd>{due} ج.م</dd></div>
                </dl>
                <label className="f6-amount-field f6-receipt-amount">
                  <span>المبلغ المطلوب (قابل للتعديل)</span>
                  <input className="f6-amount-input" type="number" min="1" value={f6Amount} onChange={(event) => setF6Amount(event.target.value)} />
                  <small>ج.م</small>
                </label>
                <button className="button primary f6-collect-btn" type="button" disabled={busy} onClick={collectTicket}>
                  {busy ? "جاري التسجيل…" : "تم التحصيل"}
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
                  placeholder="ابحث بالاسم أو الكود أو التليفون… (اختصار F6)"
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
                      <strong>{due || row.agreedFee || groupForStudent(row)?.monthlyFee || 0}</strong>
                      <small>ج.م</small>
                    </span>
                    <span className={"f6-mark" + (unpaid ? " is-due" : " is-paid")}>{unpaid ? "مستحق" : "سداد"}</span>
                  </span>
                </button>;
              })}
              {!overlayStudents.length && <div className="f6-empty">
                <span className="ms" aria-hidden="true">person_search</span>
                <b>مفيش اسم مطابق</b>
                <p>جرّب أول حرف، أو الكود، أو التليفون.</p>
              </div>}
            </div>
          </>}
        </div>
      </div>}

      {!["groups", "collection", "assignments", "parents", "students", "content", "notes", "videos", "exams", "journal", "announcements"].includes(page) && (
        <section className="card empty-workspace"><div className="empty-icon ms" aria-hidden="true">{item?.icon || "inbox"}</div><h2>{title}</h2><p>{pageCopy.description}</p></section>
      )}
    </div>
  );
}
