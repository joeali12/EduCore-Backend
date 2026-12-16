import { useCallback, useEffect, useState, type DragEvent, type FormEvent } from "react";
import { PageHeader } from "../components/PageHeader";
import { useAuth } from "../contexts/AuthContext";
import { useWorkspaceTabsOptional } from "../contexts/WorkspaceTabsContext";
import { academicService, examsService, learningService } from "../services";
import type { ExamMark, ExamRecord, ExamSubmission, GroupRecord, StudentRecord } from "../services/api-types";
import { generateFromSource } from "../lib/ai";
import { exportExamDocxClient, parseExamDocxFile, printUniversityExamBooklet, type PrintableQuestion } from "../lib/exam-export";
import type { Role } from "../types";

type ExamTab = "list" | "builder" | "import";
type DraftQuestion = {
  text: string;
  marks: number;
  questionType: "mcq" | "true_false" | "short_answer" | "essay";
  difficulty: "easy" | "medium" | "hard";
  options: string[];
  answerKey: string;
};

function toDraftQuestion(q: PrintableQuestion): DraftQuestion {
  const qt = (q.questionType || "short_answer").toLowerCase();
  const questionType: DraftQuestion["questionType"] =
    qt === "mcq" || qt === "true_false" || qt === "essay" ? qt : "short_answer";
  const diffRaw = (q.difficulty || "medium").toLowerCase();
  const difficulty: DraftQuestion["difficulty"] =
    diffRaw === "easy" || diffRaw === "hard" ? diffRaw : "medium";
  let options = Array.isArray(q.options) ? [...q.options] : [];
  if (questionType === "mcq" && options.length === 0) options = ["اختيار 1", "اختيار 2", "اختيار 3", "اختيار 4"];
  if (questionType === "true_false") options = ["صح", "خطأ"];
  return {
    text: q.text || "",
    marks: Math.max(0.5, Number(q.marks || 2)),
    questionType,
    difficulty,
    options,
    answerKey: q.answerKey || (options[0] || ""),
  };
}

export function ExamsPage({ role, subject }: { role: Role; subject?: string }) {
  const { user } = useAuth();
  const tabsCtx = useWorkspaceTabsOptional();
  const isStudent = role === "student";

  const [tab, setTab] = useState<ExamTab>("list");
  const [exams, setExams] = useState<ExamRecord[]>([]);
  const [groups, setGroups] = useState<GroupRecord[]>([]);
  const [filterGroupId, setFilterGroupId] = useState("");

  // Builder / Editor state
  const [editingExamId, setEditingExamId] = useState<string | null>(null);
  const [selectedGroupId, setSelectedGroupId] = useState("");
  const [examSubject, setExamSubject] = useState(subject || "");
  const [topic, setTopic] = useState("");
  const [title, setTitle] = useState("");
  const [instructions, setInstructions] = useState("أجب عن جميع الأسئلة التالية بوضوح.");
  const [easyCount, setEasyCount] = useState(2);
  const [mediumCount, setMediumCount] = useState(2);
  const [hardCount, setHardCount] = useState(1);
  const [totalMarksInput, setTotalMarksInput] = useState("20");
  const [qTypes, setQTypes] = useState<Record<string, boolean>>({ mcq: true, true_false: true, essay: true });
  const [questions, setQuestions] = useState<DraftQuestion[]>([]);
  const [groundedNotes, setGroundedNotes] = useState(false);

  // Word import state
  const [importTargetExamId, setImportTargetExamId] = useState<string>("");
  const [importPreview, setImportPreview] = useState<{ title: string; instructions: string; questions: DraftQuestion[] } | null>(null);
  const [dragOver, setDragOver] = useState(false);

  // Saved exam review & grading modal
  const [reviewExam, setReviewExam] = useState<ExamRecord | null>(null);
  const [examSubmissions, setExamSubmissions] = useState<ExamSubmission[]>([]);
  const [examMarks, setExamMarks] = useState<ExamMark[]>([]);
  const [gradeInputs, setGradeInputs] = useState<Record<string, string>>({});

  // Student exam-taking state + countdown timer
  const [activeStudentExam, setActiveStudentExam] = useState<ExamRecord | null>(null);
  const [studentAnswers, setStudentAnswers] = useState<Record<string, string>>({});
  const [studentResultMap, setStudentResultMap] = useState<Record<string, ExamSubmission>>({});
  const [secondsLeft, setSecondsLeft] = useState<number>(0);

  const [busy, setBusy] = useState(false);
  const [generating, setGenerating] = useState(false);
  const [notice, setNotice] = useState("");
  const [error, setError] = useState("");

  const loadData = useCallback(async () => {
    try {
      const [examsPage, groupsPage] = await Promise.all([
        examsService.list(undefined, 100),
        academicService.groups(undefined, 50),
      ]);
      setExams(examsPage.items);
      setGroups(groupsPage.items);
      if (tabsCtx?.examsGroupHint && groupsPage.items.some((g) => g.id === tabsCtx.examsGroupHint)) {
        setSelectedGroupId(tabsCtx.examsGroupHint);
        const grp = groupsPage.items.find((g) => g.id === tabsCtx.examsGroupHint);
        if (grp?.subject) setExamSubject(grp.subject);
      } else if (!selectedGroupId && groupsPage.items[0]) {
        setSelectedGroupId(groupsPage.items[0].id);
        if (!examSubject && groupsPage.items[0].subject) setExamSubject(groupsPage.items[0].subject);
      }
      if (isStudent) {
        const subMap: Record<string, ExamSubmission> = {};
        await Promise.all(
          examsPage.items.map(async (ex) => {
            const subs = await examsService.submissions(ex.id).catch(() => []);
            if (subs[0]) subMap[ex.id] = subs[0];
          }),
        );
        setStudentResultMap(subMap);
      }
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر تحميل الامتحانات.");
    }
  }, [examSubject, isStudent, selectedGroupId, tabsCtx?.examsGroupHint]);

  useEffect(() => {
    void loadData();
  }, []);

  useEffect(() => {
    if (tabsCtx?.examsGroupHint && groups.some((g) => g.id === tabsCtx.examsGroupHint)) {
      setSelectedGroupId(tabsCtx.examsGroupHint);
      setTab("builder");
    }
  }, [tabsCtx?.examsGroupHint, groups]);

  const currentGroup = groups.find((g) => g.id === selectedGroupId) || groups[0];
  const computedTotalMarks = questions.reduce((sum, q) => sum + Number(q.marks || 0), 0);

  const toggleType = (key: string) => setQTypes((curr) => ({ ...curr, [key]: !curr[key] }));

  const resetEditor = () => {
    setEditingExamId(null);
    setTitle("");
    setTopic("");
    setInstructions("أجب عن جميع الأسئلة التالية بوضوح.");
    setQuestions([]);
    setGroundedNotes(false);
  };

  const generateWithVoltIq = async (e: FormEvent) => {
    e.preventDefault();
    const totalCount = easyCount + mediumCount + hardCount;
    if (totalCount < 1) {
      setError("حدد عدد الأسئلة (سهل / متوسط / صعب) الأول.");
      return;
    }
    const chosenTypes = Object.entries(qTypes).filter(([, on]) => on).map(([k]) => k);
    if (chosenTypes.length === 0) {
      setError("اختر نوع سؤال واحد على الأقل.");
      return;
    }
    setGenerating(true);
    setError("");
    setNotice("");
    try {
      const gid = currentGroup?.id;
      const files = gid ? await learningService.listFiles(gid).catch(() => []) : [];
      const res = await generateFromSource({
        groupId: gid,
        subject: examSubject.trim() || currentGroup?.subject || "عام",
        topic: topic.trim() || title.trim() || "مراجعة عامة",
        sourceMaterial: files.map((f) => f.fileName).join("\n"),
        questionCount: totalCount,
        totalMarks: Number(totalMarksInput) || 20,
        instructions: instructions.trim() || undefined,
        easyCount,
        mediumCount,
        hardCount,
        questionTypes: chosenTypes,
      });
      setTitle(res.exam.title);
      if (res.exam.instructions) setInstructions(res.exam.instructions);
      setGroundedNotes(Boolean(res.exam.groundedInNotes));
      setQuestions(res.exam.questions.map((q) => toDraftQuestion(q)));
      setNotice(`Volt IQ جهّز لك ${res.exam.questions.length} سؤال! تقدر تعدّل أي سؤال أو تضيف وتنشر للطلاب.`);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر توليد مسودة الامتحان.");
    } finally {
      setGenerating(false);
    }
  };

  const addManualQuestion = (qType: DraftQuestion["questionType"] = "mcq") => {
    setQuestions((curr) => [
      ...curr,
      {
        text: "",
        marks: 2,
        questionType: qType,
        difficulty: "medium",
        options: qType === "mcq" ? ["الاختيار الأول", "الاختيار الثاني", "الاختيار الثالث", "الاختيار الرابع"] : qType === "true_false" ? ["صح", "خطأ"] : [],
        answerKey: qType === "mcq" ? "الاختيار الأول" : qType === "true_false" ? "صح" : "",
      },
    ]);
  };

  const updateQuestion = (index: number, patch: Partial<DraftQuestion>) => {
    setQuestions((curr) => curr.map((item, idx) => (idx === index ? { ...item, ...patch } : item)));
  };

  const updateOption = (qIndex: number, optIndex: number, value: string) => {
    setQuestions((curr) =>
      curr.map((item, idx) => {
        if (idx !== qIndex) return item;
        const nextOpts = [...(item.options || [])];
        const prev = nextOpts[optIndex];
        nextOpts[optIndex] = value;
        return {
          ...item,
          options: nextOpts,
          answerKey: item.answerKey === prev ? value : item.answerKey,
        };
      }),
    );
  };

  const removeQuestion = (index: number) => {
    setQuestions((curr) => curr.filter((_, idx) => idx !== index));
  };

  const saveExamToDb = async (publish: boolean) => {
    if (!currentGroup?.id && !editingExamId) {
      setError("اختار المجموعة الأول.");
      return;
    }
    if (questions.length === 0 || questions.some((q) => !q.text.trim())) {
      setError("أضف سؤالاً واحداً على الأقل وتأكد إن نص كل سؤال مكتوب.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      const payloadQuestions = questions.map((q) => ({
        text: q.text.trim(),
        marks: Math.max(0.5, Number(q.marks || 1)),
        questionType: q.questionType,
        difficulty: q.difficulty,
        options: q.questionType === "mcq" || q.questionType === "true_false" ? q.options : [],
        answerKey: q.answerKey?.trim() || undefined,
      }));
      const examTitle = title.trim() || `امتحان ${topic.trim() || currentGroup?.name || "جديد"}`;

      if (editingExamId) {
        const updated = await examsService.update(editingExamId, {
          title: examTitle,
          instructions: instructions.trim() || undefined,
          questions: payloadQuestions,
          publish,
        });
        setNotice(publish ? `تم حفظ التعديلات ونشر "${updated.title}" للطلاب!` : `تم حفظ التعديلات على "${updated.title}" في قاعدة البيانات.`);
      } else {
        const created = await examsService.create({
          groupId: currentGroup!.id,
          title: examTitle,
          instructions: instructions.trim() || undefined,
          questions: payloadQuestions,
        });
        setEditingExamId(created.id);
        if (publish) {
          await examsService.approve(created.id);
          setNotice(`تم حفظ ونشر "${created.title}" على منصة الطلاب للمجموعة!`);
        } else {
          setNotice(`تم حفظ الامتحان كمسودة (${created.title}).`);
        }
      }
      await loadData();
      setTab("list");
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "فشل حفظ الامتحان في قاعدة البيانات.");
    } finally {
      setBusy(false);
    }
  };

  const loadExamIntoEditor = (exam: ExamRecord) => {
    setEditingExamId(exam.id);
    setSelectedGroupId(exam.groupId);
    const grp = groups.find((g) => g.id === exam.groupId);
    if (grp?.subject) setExamSubject(grp.subject);
    setTitle(exam.title);
    setInstructions(exam.instructions || "");
    setQuestions(exam.questions.map((q) => toDraftQuestion(q)));
    setTab("builder");
    setNotice(`تم تحميل "${exam.title}" للتعديل وإضافة أو تعديل الأسئلة.`);
  };

  const handleDocxFile = async (file: File | null | undefined) => {
    if (!file) return;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      const parsed = await parseExamDocxFile(file);
      setImportPreview({
        title: parsed.title,
        instructions: parsed.instructions,
        questions: parsed.questions.map((q) => toDraftQuestion(q)),
      });
      setNotice(`تمت قراءة ${parsed.questions.length} سؤال من ملف "${file.name}" بنجاح!`);
    } catch (cause) {
      setImportPreview(null);
      setError(cause instanceof Error ? cause.message : "تعذر قراءة ملف Word.");
    } finally {
      setBusy(false);
    }
  };

  const applyImportToEditor = () => {
    if (!importPreview) return;
    setEditingExamId(importTargetExamId || null);
    if (importTargetExamId) {
      const target = exams.find((x) => x.id === importTargetExamId);
      if (target) setSelectedGroupId(target.groupId);
    }
    setTitle(importPreview.title);
    setInstructions(importPreview.instructions || "أجب عن جميع الأسئلة.");
    setQuestions(importPreview.questions);
    setTab("builder");
    setNotice("تم تحميل أسئلة ملف Word داخل المحرر. راجعها واضغط «حفظ في قاعدة البيانات».");
  };

  const saveImportedDirectly = async (publish: boolean) => {
    if (!importPreview) return;
    if (!currentGroup?.id && !importTargetExamId) {
      setError("اختار المجموعة الأول.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      const payloadQuestions = importPreview.questions.map((q) => ({
        text: q.text.trim(),
        marks: Math.max(0.5, Number(q.marks || 1)),
        questionType: q.questionType,
        difficulty: q.difficulty,
        options: q.questionType === "mcq" || q.questionType === "true_false" ? q.options : [],
        answerKey: q.answerKey?.trim() || undefined,
      }));
      if (importTargetExamId) {
        const updated = await examsService.update(importTargetExamId, {
          title: importPreview.title,
          instructions: importPreview.instructions || undefined,
          questions: payloadQuestions,
          publish,
        });
        setNotice(publish ? `تم تحديث "${updated.title}" من Word ونشره للطلاب!` : `تم تحديث "${updated.title}" في قاعدة البيانات من ملف Word.`);
      } else {
        const created = await examsService.create({
          groupId: currentGroup!.id,
          title: importPreview.title,
          instructions: importPreview.instructions || undefined,
          questions: payloadQuestions,
        });
        if (publish) await examsService.approve(created.id);
        setNotice(publish ? `تم استيراد "${created.title}" من Word ونشره لطلاب المجموعة!` : `تم حفظ الامتحان المستورد "${created.title}" في قاعدة البيانات.`);
      }
      setImportPreview(null);
      await loadData();
      setTab("list");
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "فشل حفظ الامتحان المستورد.");
    } finally {
      setBusy(false);
    }
  };

  const printSavedPdf = async (exam: ExamRecord) => {
    setBusy(true);
    setError("");
    try {
      const grp = groups.find((g) => g.id === exam.groupId);
      const rosterPage = await academicService.groupStudents(exam.groupId, undefined, 100).catch(() => ({ items: [] as StudentRecord[] }));
      const ok = printUniversityExamBooklet(
        exam.questions,
        rosterPage.items,
        {
          title: exam.title,
          instructions: exam.instructions,
          subject: grp?.subject || subject || "عام",
          groupName: grp?.name || "المجموعة",
          teacherName: user?.name || "المدرس",
          tenantName: user?.tenantName || "EduCore",
          totalMarks: exam.totalMarks,
        },
        false,
      );
      if (!ok) setError("المتصفح منع نافذة الطباعة.");
      else setNotice(`تم تجهيز ${rosterPage.items.length || 1} ورقة امتحان بنسق جامعي وQR ولوجو EduCore.`);
    } finally {
      setBusy(false);
    }
  };

  const downloadSavedDocx = async (exam: ExamRecord) => {
    const grp = groups.find((g) => g.id === exam.groupId);
    await exportExamDocxClient(
      exam.questions,
      {
        title: exam.title,
        instructions: exam.instructions,
        subject: grp?.subject || subject || "عام",
        groupName: grp?.name || "المجموعة",
        teacherName: user?.name || "المدرس",
        tenantName: user?.tenantName || "EduCore",
        totalMarks: exam.totalMarks,
      },
      false,
    );
    setNotice("تم تحميل ملف Word القابل للتعديل. بعد تعديله تقدر ترفعه من تبويب «استيراد Word».");
  };

  const openExamReview = async (exam: ExamRecord) => {
    setReviewExam(exam);
    setBusy(true);
    try {
      const [subs, mrks] = await Promise.all([
        examsService.submissions(exam.id).catch(() => []),
        examsService.marks(exam.id).catch(() => []),
      ]);
      setExamSubmissions(subs);
      setExamMarks(mrks);
      const init: Record<string, string> = {};
      for (const s of subs) init[s.studentId] = String(s.finalScore ?? s.autoScore ?? 0);
      setGradeInputs(init);
    } finally {
      setBusy(false);
    }
  };

  const saveStudentGrade = async (studentId: string) => {
    if (!reviewExam) return;
    const score = Math.max(0, Math.min(reviewExam.totalMarks, Number(gradeInputs[studentId] || 0)));
    setBusy(true);
    try {
      await examsService.grade(reviewExam.id, [{ studentId, score, notes: "اعتماد المدرس" }]);
      setNotice("تم حفظ الدرجة واعتمادها.");
      await openExamReview(reviewExam);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر حفظ الدرجة.");
    } finally {
      setBusy(false);
    }
  };

  const submitStudentExamInternal = useCallback(async (examObj: ExamRecord, ansMap: Record<string, string>) => {
    setBusy(true);
    setError("");
    try {
      const answers = examObj.questions.map((q) => ({ questionId: q.id, answer: ansMap[q.id] || "" }));
      const res = await examsService.submit(examObj.id, answers);
      setStudentResultMap((curr) => ({ ...curr, [examObj.id]: res }));
      setActiveStudentExam(null);
      setNotice("تم تسليم الامتحان وتصحيحه بنجاح!");
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "تعذر تسليم الامتحان.");
    } finally {
      setBusy(false);
    }
  }, []);

  const submitStudentExam = async (e: FormEvent) => {
    e.preventDefault();
    if (!activeStudentExam) return;
    await submitStudentExamInternal(activeStudentExam, studentAnswers);
  };

  useEffect(() => {
    if (!activeStudentExam || secondsLeft <= 0) return;
    const timer = window.setInterval(() => {
      setSecondsLeft((prev) => {
        if (prev <= 1) {
          window.clearInterval(timer);
          void submitStudentExamInternal(activeStudentExam, studentAnswers);
          return 0;
        }
        return prev - 1;
      });
    }, 1000);
    return () => window.clearInterval(timer);
  }, [activeStudentExam, secondsLeft, studentAnswers, submitStudentExamInternal]);

  const visibleExams = filterGroupId ? exams.filter((e) => e.groupId === filterGroupId) : exams;

  if (isStudent) {
    return (
      <div className="workspace-page">
        <PageHeader title="الامتحانات" description="امتحاناتك المنشورة من مدرسك — ابدأ الحل واحصل على نتيجتك فوراً." />
        {notice && <div className="inline-notice" role="status">{notice}</div>}
        {error && <div className="inline-notice error-notice" role="alert">{error}</div>}
        {activeStudentExam ? (
          <form className="card stack-form" onSubmit={submitStudentExam}>
            <div className="section-heading">
              <div>
                <h2>{activeStudentExam.title}</h2>
                <p className="muted">الدرجة الكلية: {activeStudentExam.totalMarks} درجة · {activeStudentExam.instructions || "أجب عن جميع الأسئلة"}</p>
              </div>
              <div className="row-actions">
                <span className={"status " + (secondsLeft <= 120 ? "status-danger" : "status-dark")} dir="ltr" style={{ fontVariantNumeric: "tabular-nums" }}>
                  {String(Math.floor(secondsLeft / 60)).padStart(2, "0")}:{String(secondsLeft % 60).padStart(2, "0")} ⏱
                </span>
                <button type="button" className="button outline compact" onClick={() => setActiveStudentExam(null)}>رجوع</button>
              </div>
            </div>
            {activeStudentExam.questions.map((q, idx) => (
              <div className="student-q-card" key={q.id}>
                <div className="q-title-row">
                  <b>{idx + 1}. {q.text}</b>
                  <span className="status status-dark">{q.marks} د</span>
                </div>
                {(q.options && q.options.length > 0) || q.questionType === "true_false" ? (
                  <div className="answer-options">
                    {(q.options && q.options.length > 0 ? q.options : ["صح", "خطأ"]).map((opt) => (
                      <button
                        key={opt}
                        type="button"
                        className={"answer-option" + (studentAnswers[q.id] === opt ? " chosen" : "")}
                        onClick={() => setStudentAnswers((curr) => ({ ...curr, [q.id]: opt }))}
                      >
                        <span className="radio-mark" />
                        <span>{opt}</span>
                      </button>
                    ))}
                  </div>
                ) : (
                  <textarea
                    className="input"
                    style={{ minHeight: "84px", marginTop: "8px" }}
                    placeholder="اكتب إجابتك هنا…"
                    value={studentAnswers[q.id] || ""}
                    onChange={(e) => setStudentAnswers((curr) => ({ ...curr, [q.id]: e.target.value }))}
                    required
                  />
                )}
              </div>
            ))}
            <button type="submit" className="button primary" disabled={busy}>تسليم الامتحان</button>
          </form>
        ) : (
          <section className="card table-card">
            <div className="section-heading"><div><h2>امتحانات مجموعتك</h2><p className="muted">{exams.length} امتحان متاح</p></div></div>
            {exams.length ? exams.map((exam) => {
              const sub = studentResultMap[exam.id];
              return (
                <div className="list-row" style={{ paddingInline: "21px" }} key={exam.id}>
                  <span className="list-avatar ms" aria-hidden="true">quiz</span>
                  <div className="row-copy">
                    <b>{exam.title}</b>
                    <span className="muted">{exam.questions.length} سؤال · الدرجة: {exam.totalMarks}</span>
                  </div>
                  {sub ? (
                    <span className="status status-ok">
                      {sub.finalScore !== null ? `تم التسليم · ${sub.finalScore}/${exam.totalMarks}` : `تم التسليم (أولي: ${sub.autoScore ?? 0})`}
                    </span>
                  ) : (
                    <button type="button" className="button primary compact" onClick={() => { setActiveStudentExam(exam); setStudentAnswers({}); setSecondsLeft(Math.max(10, exam.questions.length * 3) * 60); }}>
                      ابدأ الامتحان
                    </button>
                  )}
                </div>
              );
            }) : <div className="empty-state">مفيش امتحانات منشورة لمجموعتك دلوقتي.</div>}
          </section>
        )}
      </div>
    );
  }

  return (
    <div className="workspace-page">
      <PageHeader
        title="إدارة وتصميم الامتحانات"
        description="أنشئ الامتحان بالذكاء الاصطناعي (Volt IQ) أو يدوياً، عدّله في Word ثم ارفعه ليتحفظ في قاعدة بياناتك وينزل للطلاب."
        action={
          <button
            type="button"
            className="button primary"
            onClick={() => {
              resetEditor();
              setTab("builder");
            }}
          >
            <span className="ms" aria-hidden="true">add_circle</span>
            إنشاء امتحان جديد
          </button>
        }
      />

      {notice && <div className="inline-notice" role="status">{notice}</div>}
      {error && <div className="inline-notice error-notice" role="alert">{error}</div>}

      <div className="ai-tabs" role="tablist" aria-label="أقسام الامتحانات">
        <button type="button" role="tab" aria-selected={tab === "list"} className={"ai-tab" + (tab === "list" ? " active" : "")} onClick={() => setTab("list")}>
          <span className="ms" aria-hidden="true">inventory_2</span>
          الامتحانات المسجلة ({exams.length})
        </button>
        <button type="button" role="tab" aria-selected={tab === "builder"} className={"ai-tab" + (tab === "builder" ? " active" : "")} onClick={() => setTab("builder")}>
          <span className="ms" aria-hidden="true">edit_note</span>
          {editingExamId ? "تعديل الامتحان" : "إنشاء / مسودة امتحان"}
        </button>
        <button type="button" role="tab" aria-selected={tab === "import"} className={"ai-tab" + (tab === "import" ? " active" : "")} onClick={() => setTab("import")}>
          <span className="ms" aria-hidden="true">upload_file</span>
          استيراد تعديلات Word (.docx)
        </button>
      </div>

      {tab === "list" && (
        <section className="card table-card">
          <div className="section-heading">
            <div>
              <h2>بنك امتحاناتك</h2>
              <p className="muted">{visibleExams.length} امتحان مسجل</p>
            </div>
            <select className="input" style={{ maxWidth: "240px", minHeight: "38px" }} value={filterGroupId} onChange={(e) => setFilterGroupId(e.target.value)}>
              <option value="">كل المجموعات</option>
              {groups.map((g) => <option key={g.id} value={g.id}>{g.name}</option>)}
            </select>
          </div>
          {visibleExams.length ? visibleExams.map((exam) => {
            const grp = groups.find((g) => g.id === exam.groupId);
            const approved = /approv|publish/i.test(exam.status);
            return (
              <div className="list-row" style={{ paddingInline: "21px", flexWrap: "wrap", paddingBlock: "10px" }} key={exam.id}>
                <span className="list-avatar ms" aria-hidden="true">quiz</span>
                <div className="row-copy">
                  <b>{exam.title}</b>
                  <span className="muted">{grp?.name || "مجموعة"} · {exam.questions.length} سؤال · {exam.totalMarks} درجة</span>
                </div>
                <div className="row-actions">
                  <span className={"status " + (approved ? "status-ok" : "status-warn")}>{approved ? "منشور للطلاب" : "مسودة"}</span>
                  <button type="button" className="button outline compact" onClick={() => loadExamIntoEditor(exam)}>تعديل الأسئلة</button>
                  {!approved && (
                    <button
                      type="button"
                      className="button primary compact"
                      disabled={busy}
                      onClick={async () => {
                        setBusy(true);
                        try {
                          await examsService.approve(exam.id);
                          setNotice(`تم اعتماد ونشر "${exam.title}" لطلاب المجموعة.`);
                          await loadData();
                        } finally { setBusy(false); }
                      }}
                    >
                      نشر للطلاب
                    </button>
                  )}
                  <button type="button" className="button outline compact" onClick={() => { void downloadSavedDocx(exam); }}>Word</button>
                  <button type="button" className="button secondary compact" disabled={busy} onClick={() => { void printSavedPdf(exam); }}>PDF جامعي (+QR)</button>
                  <button type="button" className="text-button" onClick={() => { void openExamReview(exam); }}>التسليمات والدرجات</button>
                  <button
                    type="button"
                    className="text-button"
                    style={{ color: "#b91c1c" }}
                    disabled={busy}
                    onClick={async () => {
                      setBusy(true);
                      setError("");
                      try {
                        await examsService.delete(exam.id);
                        setNotice(`تم حذف / أرشفة امتحان "${exam.title}".`);
                        if (editingExamId === exam.id) resetEditor();
                        await loadData();
                      } catch (cause) {
                        setError(cause instanceof Error ? cause.message : "تعذر حذف الامتحان.");
                      } finally {
                        setBusy(false);
                      }
                    }}
                  >
                    حذف
                  </button>
                </div>
              </div>
            );
          }) : <div className="empty-state">مفيش امتحانات محفوظة. ابدأ بإنشاء امتحان من تبويب «إنشاء / مسودة امتحان».</div>}
        </section>
      )}

      {tab === "builder" && (
        <div className="draft-workspace">
          {editingExamId && (
            <div className="inline-notice" style={{ justifyContent: "space-between" }}>
              <span>أنت تعدّل الآن امتحاناً محفوظاً في قاعدة البيانات: <b>{title || "بدون عنوان"}</b> — أي تعديل أو إضافة أسئلة سيتحفظ مباشرة عند الضغط على حفظ.</span>
              <button type="button" className="button outline compact" onClick={resetEditor}>بدء امتحان جديد</button>
            </div>
          )}

          <form className="card stack-form" onSubmit={generateWithVoltIq}>
            <div className="section-heading" style={{ marginBottom: 0 }}>
              <div style={{ display: "flex", alignItems: "center", gap: "10px" }}>
                <img src="/volt-iq-ai-mark.png" alt="Volt IQ" style={{ width: "36px", height: "36px", objectFit: "contain" }} />
                <div>
                  <h2>مولّد الامتحانات الذكي — Volt IQ</h2>
                  <p className="muted">حدّد المجموعة وتوزيع الصعوبة لتوليد مسودة فورية أو أضف أسئلتك يدوياً بالأسفل.</p>
                </div>
              </div>
              {groundedNotes && <span className="status status-ok">مرتبط بمذكرات المجموعة</span>}
            </div>

            <div className="form-pair">
              <label className="field-label">
                المجموعة
                <select
                  className="input"
                  value={currentGroup?.id || ""}
                  disabled={Boolean(editingExamId)}
                  onChange={(e) => {
                    setSelectedGroupId(e.target.value);
                    const g = groups.find((x) => x.id === e.target.value);
                    if (g?.subject) setExamSubject(g.subject);
                  }}
                >
                  {groups.map((g) => <option key={g.id} value={g.id}>{g.name} ({g.activeEnrollments} طالب)</option>)}
                </select>
              </label>
              <label className="field-label">
                المادة
                <input className="input" value={examSubject} onChange={(e) => setExamSubject(e.target.value)} placeholder="مثال: أحياء / فيزياء" />
              </label>
            </div>

            <div className="form-pair">
              <label className="field-label">
                الموضوع / الفصل
                <input className="input" value={topic} onChange={(e) => setTopic(e.target.value)} placeholder="مثال: البناء الضوئي والتنفس الخلوي" />
              </label>
              <label className="field-label">
                إجمالي الدرجات المطلوب
                <input className="input" type="number" min="5" max="500" value={totalMarksInput} onChange={(e) => setTotalMarksInput(e.target.value)} />
              </label>
            </div>

            <div className="diff-picker-box">
              <div className="diff-picker-title">توزيع مستويات الصعوبة (الإجمالي: {easyCount + mediumCount + hardCount} أسئلة)</div>
              <div className="diff-counters">
                <label className="diff-counter easy"><span>سهل</span><input className="input" type="number" min="0" max="20" value={easyCount} onChange={(e) => setEasyCount(Math.max(0, Number(e.target.value) || 0))} /></label>
                <label className="diff-counter medium"><span>متوسط</span><input className="input" type="number" min="0" max="20" value={mediumCount} onChange={(e) => setMediumCount(Math.max(0, Number(e.target.value) || 0))} /></label>
                <label className="diff-counter hard"><span>صعب</span><input className="input" type="number" min="0" max="20" value={hardCount} onChange={(e) => setHardCount(Math.max(0, Number(e.target.value) || 0))} /></label>
              </div>
              <div className="filter-pills" style={{ marginTop: "8px" }}>
                <button type="button" className={"pill-btn" + (qTypes.mcq ? " active" : "")} onClick={() => toggleType("mcq")}>اختيار من متعدد</button>
                <button type="button" className={"pill-btn" + (qTypes.true_false ? " active" : "")} onClick={() => toggleType("true_false")}>صح وخطأ</button>
                <button type="button" className={"pill-btn" + (qTypes.essay ? " active" : "")} onClick={() => toggleType("essay")}>مقالي</button>
              </div>
            </div>

            <div className="row-actions">
              <button type="submit" className="button primary" disabled={generating || busy}>
                {generating ? "Volt IQ بيكتب الأسئلة…" : "توليد مسودة بـ Volt IQ"}
              </button>
              <button type="button" className="button secondary" onClick={() => addManualQuestion("mcq")}>+ سؤال اختيارات يدوي</button>
              <button type="button" className="button outline" onClick={() => addManualQuestion("essay")}>+ سؤال مقالي يدوي</button>
            </div>
          </form>

          <section className="card draft-editor">
            <div className="section-heading">
              <div>
                <h2>محرر أسئلة الامتحان ({questions.length} سؤال)</h2>
                <p className="muted">إجمالي الدرجات المحسوبة: {computedTotalMarks} درجة · المجموعة: {currentGroup?.name || "—"}</p>
              </div>
            </div>

            <div className="form-pair">
              <label className="field-label">
                عنوان الامتحان
                <input className="input" value={title} onChange={(e) => setTitle(e.target.value)} placeholder="مثال: اختبار الشهر الأول — أحياء" />
              </label>
              <label className="field-label">
                تعليمات الامتحان
                <input className="input" value={instructions} onChange={(e) => setInstructions(e.target.value)} />
              </label>
            </div>

            {questions.length === 0 ? (
              <div className="empty-state">اضغط «توليد مسودة بـ Volt IQ» أو أضف أسئلة يدوياً للبدء.</div>
            ) : (
              questions.map((q, idx) => (
                <article className="draft-question-card" key={idx}>
                  <div className="draft-q-top">
                    <span className="badge-num">سؤال {idx + 1}</span>
                    <select className="input compact-select" value={q.questionType} onChange={(e) => {
                      const nextType = e.target.value as DraftQuestion["questionType"];
                      const opts = nextType === "true_false" ? ["صح", "خطأ"] : nextType === "mcq" ? (q.options.length ? q.options : ["اختيار 1", "اختيار 2", "اختيار 3", "اختيار 4"]) : [];
                      updateQuestion(idx, { questionType: nextType, options: opts });
                    }}>
                      <option value="mcq">اختيار من متعدد</option>
                      <option value="true_false">صح وخطأ</option>
                      <option value="short_answer">إجابة قصيرة</option>
                      <option value="essay">مقالي</option>
                    </select>
                    <select className="input compact-select" value={q.difficulty} onChange={(e) => updateQuestion(idx, { difficulty: e.target.value as DraftQuestion["difficulty"] })}>
                      <option value="easy">سهل</option>
                      <option value="medium">متوسط</option>
                      <option value="hard">صعب</option>
                    </select>
                    <input className="input compact-marks" type="number" step="0.5" min="0.5" value={q.marks} onChange={(e) => updateQuestion(idx, { marks: Math.max(0.5, Number(e.target.value) || 1) })} />
                    <button type="button" className="text-button" onClick={() => removeQuestion(idx)}>حذف</button>
                  </div>
                  <textarea className="input" rows={2} value={q.text} placeholder="اكتب نص السؤال هنا…" onChange={(e) => updateQuestion(idx, { text: e.target.value })} />
                  {(q.questionType === "mcq" || q.questionType === "true_false") && (
                    <div className="draft-opts-grid">
                      {q.options.map((opt, oIdx) => (
                        <input key={oIdx} className="input" value={opt} onChange={(e) => updateOption(idx, oIdx, e.target.value)} placeholder={`اختيار ${oIdx + 1}`} />
                      ))}
                    </div>
                  )}
                  <label className="field-label">
                    الإجابة الصحيحة / النموذجية
                    <input className="input" value={q.answerKey} onChange={(e) => updateQuestion(idx, { answerKey: e.target.value })} />
                  </label>
                </article>
              ))
            )}

            <div className="row-actions" style={{ marginTop: "6px" }}>
              <button type="button" className="button secondary" disabled={busy || questions.length === 0} onClick={() => { void saveExamToDb(false); }}>
                حفظ كمسودة في قاعدة البيانات
              </button>
              <button type="button" className="button primary" disabled={busy || questions.length === 0} onClick={() => { void saveExamToDb(true); }}>
                حفظ ونشر للطلاب الآن
              </button>
              <button
                type="button"
                className="button outline"
                disabled={questions.length === 0}
                onClick={() => {
                  void exportExamDocxClient(questions, {
                    title: title || "امتحان",
                    instructions,
                    subject: examSubject || currentGroup?.subject || "عام",
                    groupName: currentGroup?.name || "المجموعة",
                    teacherName: user?.name || "المدرس",
                    tenantName: user?.tenantName || "EduCore",
                    totalMarks: computedTotalMarks,
                  }, true);
                }}
              >
                تحميل Word (.docx)
              </button>
              <button
                type="button"
                className="button outline"
                disabled={questions.length === 0}
                onClick={async () => {
                  const roster = currentGroup ? await academicService.groupStudents(currentGroup.id, undefined, 100).catch(() => ({ items: [] as StudentRecord[] })) : { items: [] as StudentRecord[] };
                  printUniversityExamBooklet(questions, roster.items, {
                    title: title || "امتحان",
                    instructions,
                    subject: examSubject || currentGroup?.subject || "عام",
                    groupName: currentGroup?.name || "المجموعة",
                    teacherName: user?.name || "المدرس",
                    tenantName: user?.tenantName || "EduCore",
                    totalMarks: computedTotalMarks,
                  });
                }}
              >
                طباعة PDF جامعي ({currentGroup?.activeEnrollments || 1} نسخة)
              </button>
            </div>
          </section>
        </div>
      )}

      {tab === "import" && (
        <section className="card" style={{ display: "grid", gap: "16px" }}>
          <div>
            <h2>استيراد امتحان معدّل من Word (.docx)</h2>
            <p className="muted">نزّل الامتحان Word ← عدّله أو زوّد أسئلة في Microsoft Word ← ارفعه هنا ← هيتسجّل في قاعدة بيانات امتحاناتك وتقدر تنشره للطلاب فوراً.</p>
          </div>

          <div className="form-pair">
            <label className="field-label">
              المجموعة المستهدفة
              <select className="input" value={currentGroup?.id || ""} onChange={(e) => setSelectedGroupId(e.target.value)}>
                {groups.map((g) => <option key={g.id} value={g.id}>{g.name}</option>)}
              </select>
            </label>
            <label className="field-label">
              تحديث امتحان موجود (اختياري)
              <select className="input" value={importTargetExamId} onChange={(e) => setImportTargetExamId(e.target.value)}>
                <option value="">إنشاء امتحان جديد من الملف</option>
                {exams.map((ex) => <option key={ex.id} value={ex.id}>تحديث: {ex.title}</option>)}
              </select>
            </label>
          </div>

          <label
            className={"docx-dropzone" + (dragOver ? " is-over" : "")}
            onDragOver={(e: DragEvent) => { e.preventDefault(); setDragOver(true); }}
            onDragLeave={() => setDragOver(false)}
            onDrop={(e: DragEvent) => {
              e.preventDefault();
              setDragOver(false);
              void handleDocxFile(e.dataTransfer.files?.[0]);
            }}
          >
            <span className="ms" style={{ fontSize: "34px", color: "var(--accent)" }} aria-hidden="true">description</span>
            <b>اسحب ملف Word (.docx) هنا أو اضغط للاختيار</b>
            <small className="muted">يدعم ملفات EduCore Word وأي ملف به أسئلة مرقّمة مثل: 1. نص السؤال (2 درجة)</small>
            <input type="file" accept=".docx,application/vnd.openxmlformats-officedocument.wordprocessingml.document" hidden onChange={(e) => { void handleDocxFile(e.target.files?.[0]); }} />
          </label>

          {importPreview && (
            <div className="card" style={{ background: "var(--canvas)", display: "grid", gap: "10px" }}>
              <div className="section-heading" style={{ marginBottom: 0 }}>
                <div>
                  <h3>معاينة المستند: {importPreview.title}</h3>
                  <p className="muted">{importPreview.questions.length} سؤال · إجمالي {importPreview.questions.reduce((s, q) => s + q.marks, 0)} درجة</p>
                </div>
                <div className="row-actions">
                  <button type="button" className="button outline compact" onClick={applyImportToEditor}>مراجعة وتعديل في المحرر</button>
                  <button type="button" className="button secondary compact" disabled={busy} onClick={() => { void saveImportedDirectly(false); }}>حفظ كمسودة</button>
                  <button type="button" className="button primary compact" disabled={busy} onClick={() => { void saveImportedDirectly(true); }}>حفظ ونشر للطلاب</button>
                </div>
              </div>
              {importPreview.questions.map((q, i) => (
                <div key={i} className="list-row" style={{ minHeight: "auto", paddingBlock: "8px" }}>
                  <span className="badge-num">{i + 1}</span>
                  <div className="row-copy">
                    <b>{q.text}</b>
                    <span className="muted">{q.questionType === "mcq" ? `${q.options.length} اختيارات` : q.questionType} · {q.marks} درجة {q.answerKey ? `· الإجابة: ${q.answerKey}` : ""}</span>
                  </div>
                </div>
              ))}
            </div>
          )}
        </section>
      )}

      {reviewExam && (
        <div className="modal-backdrop" role="dialog" aria-modal="true">
          <div className="modal-card modal-wide" style={{ maxHeight: "88vh", overflow: "auto" }}>
            <div className="section-heading" style={{ marginBottom: 0 }}>
              <div><h2>نتائج وتسليمات: {reviewExam.title}</h2><p className="muted">{examSubmissions.length} تسليم · {examMarks.length} درجة مرصودة</p></div>
              <button type="button" className="icon-button" aria-label="إغلاق" onClick={() => setReviewExam(null)}><span className="ms" aria-hidden="true">close</span></button>
            </div>
            {examSubmissions.length === 0 ? (
              <p className="muted">لم يقم أي طالب بتسليم هذا الامتحان أونلاين بعد.</p>
            ) : (
              examSubmissions.map((sub) => (
                <div className="card" style={{ padding: "14px", display: "grid", gap: "8px" }} key={sub.id}>
                  <div className="section-heading" style={{ marginBottom: 0 }}>
                    <div><b>{sub.studentName}</b> <small className="muted" dir="ltr">({sub.studentCode})</small></div>
                    <span className="status status-ok">تلقائي: {sub.autoScore ?? 0} / {reviewExam.totalMarks}</span>
                  </div>
                  {sub.answers.map((ans, idx) => (
                    <div key={ans.questionId} style={{ fontSize: "12px", borderTop: "1px solid var(--line)", paddingTop: "6px" }}>
                      <b>س{idx + 1}: {ans.questionText}</b>
                      <div>إجابة الطالب: <span>{ans.answer || "—"}</span> {ans.isCorrect === true ? "✅" : ans.isCorrect === false ? "❌" : ""}</div>
                    </div>
                  ))}
                  <div className="row-actions">
                    <label style={{ display: "inline-flex", alignItems: "center", gap: "6px", fontSize: "12px" }}>
                      <span>الدرجة النهائية:</span>
                      <input className="input" style={{ width: "90px", minHeight: "34px" }} type="number" step="0.5" min="0" max={reviewExam.totalMarks} value={gradeInputs[sub.studentId] || "0"} onChange={(e) => setGradeInputs((c) => ({ ...c, [sub.studentId]: e.target.value }))} />
                    </label>
                    <button type="button" className="button primary compact" disabled={busy} onClick={() => { void saveStudentGrade(sub.studentId); }}>اعتماد الدرجة</button>
                  </div>
                </div>
              ))
            )}
          </div>
        </div>
      )}
    </div>
  );
}
