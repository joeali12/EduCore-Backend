import { useEffect, useState, type FormEvent } from "react";
import { PageHeader } from "../components/PageHeader";
import type { Role } from "../types";
import { academicService, learningService } from "../services";
import { askFromSource, generateFromSource, type ParsedExam } from "../lib/ai";
import type { StudentRecord } from "../services/api-types";
import { qrImageUrl } from "../lib/fuzzy";

type TabId = "chat" | "draft";
type Message = { from: "student" | "assistant"; text: string };
type Conversation = { id: string; title: string; messages: Message[]; updatedAt: string };
const icon = (name: string) => <span className="ms" aria-hidden="true">{name}</span>;
const CHAT_GEN = "3";

function wipeOldMemory() {
  if (typeof localStorage === "undefined") return;
  if (localStorage.getItem("educore.chat.gen") === CHAT_GEN) return;
  const keys = [...Object.keys(localStorage)];
  for (const key of keys) {
    if (key.startsWith("educore.ai.chats") || key === "educore.sources") localStorage.removeItem(key);
  }
  try { sessionStorage.removeItem("educore.sources"); } catch { /* optional */ }
  localStorage.setItem("educore.chat.gen", CHAT_GEN);
}

wipeOldMemory();

function readChatHistory(key: string): Conversation[] {
  try {
    const saved = localStorage.getItem(key);
    if (!saved) return [];
    const parsed = JSON.parse(saved) as Conversation[];
    return Array.isArray(parsed) ? parsed.filter((item) => item && typeof item.id === "string" && Array.isArray(item.messages)) : [];
  } catch { return []; }
}

function ChatTab({ role, userId }: {
  role: Role; userId: string;
}) {
  const student = role === "student";
  const storageKey = `educore.ai.chats.${userId}.${role}`;
  const [conversations, setConversations] = useState<Conversation[]>(() => readChatHistory(storageKey));
  const [activeId, setActiveId] = useState(() => readChatHistory(storageKey)[0]?.id || crypto.randomUUID());
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(false);
  const activeConversation = conversations.find((conversation) => conversation.id === activeId);
  const messages = activeConversation?.messages || [];
  const prompts = student
    ? ["مش فاهم الحتة دي، فهمّني", "لمّحلي من غير ما تقول الإجابة", "اختبرني سؤال واحد كده"]
    : ["النهاردة المجموعة عاملة إيه؟", "مين العيال اللي محتاجين متابعة؟", "طلع لي سؤال من الدرس"];
  useEffect(() => {
    try { localStorage.setItem(storageKey, JSON.stringify(conversations)); } catch { /* optional */ }
  }, [storageKey, conversations]);

  const send = async (event: FormEvent) => {
    event.preventDefault();
    if (!text.trim() || busy) return;
    const question = text.trim();
    setText("");
    setBusy(true);
    const userMessage: Message = { from: "student", text: question };
    try {
      const answer = await askFromSource({
        question,
        subject: "عام",
        history: messages.slice(-8).map((item) => ({
          role: item.from === "assistant" ? "assistant" : "user",
          content: item.text.slice(0, 800),
        })),
      });
      commit(question, [userMessage, { from: "assistant", text: answer }]);
    } catch (cause) {
      commit(question, [userMessage, { from: "assistant", text: cause instanceof Error ? cause.message : "فشل الـ AI" }]);
    } finally { setBusy(false); }
  };

  const commit = (question: string, newMessages: Message[]) => {
    const questionTitle = question.length > 44 ? `${question.slice(0, 44)}…` : question;
    setConversations((current) => {
      const existing = current.find((conversation) => conversation.id === activeId);
      const updated: Conversation = existing
        ? { ...existing, messages: [...existing.messages, ...newMessages], updatedAt: new Date().toISOString() }
        : { id: activeId, title: questionTitle, messages: newMessages, updatedAt: new Date().toISOString() };
      return [updated, ...current.filter((conversation) => conversation.id !== activeId)];
    });
  };

  const formatChatTime = (value: string) => new Intl.DateTimeFormat("ar-EG", { hour: "numeric", minute: "2-digit" }).format(new Date(value));
  return <div className="chat-history-layout gpt-layout">
    <aside className="card chat-history-panel" aria-label="المحادثات السابقة">
      <div className="chat-history-heading"><div><h2>المحادثات</h2><p className="muted">{conversations.length}</p></div>
        <button className="icon-button" type="button" aria-label="محادثة جديدة" onClick={() => { setActiveId(crypto.randomUUID()); setText(""); }}>{icon("add")}</button>
      </div>
      {conversations.length === 0 ? <div className="chat-history-empty">{icon("forum")}<span>ابدأ محادثة.</span></div> : <div className="chat-history-list">{conversations.map((conversation) => <button className={"chat-history-item" + (activeId === conversation.id ? " active" : "")} type="button" key={conversation.id} onClick={() => { setActiveId(conversation.id); setText(""); }}><span className="chat-history-item-icon ms" aria-hidden="true">forum</span><span className="chat-history-item-copy"><b>{conversation.title || "محادثة جديدة"}</b><small>{formatChatTime(conversation.updatedAt)}</small></span></button>)}</div>}
    </aside>
    <section className="card chat-workspace">
      <div className="chat-messages" aria-live="polite">
        {messages.length === 0 ? <div className="chat-welcome"><div className="welcome-glyph"><img src="/volt-iq-ai-mark.png" alt="" /></div>
          <b>{student ? "مساعد المذاكرة" : "مساعد المدرس"}</b>
          <p>{student ? "اتكلم عادي بالمصري. لمّح، اشرح، أو اختبر. قولّي واقف فين." : "اتكلم عادي بالمصري. طلاب، فلوس، مجموعات، أو الدرس. قولّي محتاج إيه."}</p>
          <div className="prompt-list">{prompts.map((prompt) => <button key={prompt} className="button outline compact" onClick={() => setText(prompt)}>{prompt}</button>)}</div>
        </div> : messages.map((message, index) => <article className={"chat-message " + message.from} key={index}><div className="message-avatar">{message.from === "student" ? "أنت" : <img src="/volt-iq-ai-mark.png" alt="" />}</div><div className="message-body"><div className="message-name">{message.from === "student" ? "أنت" : "EduCore AI"}</div><div className="message-bubble" style={{ whiteSpace: "pre-wrap" }}>{message.text}</div></div></article>)}
      </div>
      <form className="chat-composer" onSubmit={(event) => { void send(event); }}>
        <label className="sr-only" htmlFor="chat-prompt">اكتب سؤالك</label>
        <input id="chat-prompt" className="input" value={text} onChange={(event) => setText(event.target.value)} placeholder={student ? "قولّي بالمصري… مش فاهم إيه؟" : "قولّي بالمصري… محتاج إيه في الشغل؟"} disabled={busy} />
        <button className="send-button" type="submit" aria-label="إرسال السؤال" disabled={busy}>{icon("arrow_upward")}</button>
      </form>
    </section>
  </div>;
}

function TeacherDraftTab({ subject }: {
  subject?: string;
}) {
  const [draft, setDraft] = useState<ParsedExam | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [noteCount, setNoteCount] = useState(0);
  const [students, setStudents] = useState<StudentRecord[]>([]);
  useEffect(() => { academicService.students(undefined, 200).then((page) => setStudents(page.items)).catch(() => undefined); }, []);
  useEffect(() => { learningService.listFiles().then((files) => setNoteCount(files.length)).catch(() => undefined); }, []);
  const generate = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const topic = String(form.get("topic"));
    const instructions = String(form.get("instructions") || "").trim();
    const count = Number(form.get("count") || 4);
    const marks = Number(form.get("marks") || 20);
    setBusy(true); setError("");
    try {
      const result = await generateFromSource({
        subject: subject || "عام",
        topic,
        sourceMaterial: "",
        questionCount: count,
        totalMarks: marks,
        instructions: instructions || "exam",
      });
      setDraft(result.exam);
    } catch (cause) { setError(cause instanceof Error ? cause.message : "فشل"); }
    finally { setBusy(false); }
  };
  const upload = async (list: FileList | null) => {
    if (!list?.length) return;
    for (const file of [...list]) {
      await learningService.uploadFile(file).catch(() => undefined);
    }
    const files = await learningService.listFiles().catch(() => []);
    setNoteCount(files.length);
  };
  const printPaper = () => {
    if (!draft) return;
    const questions = draft.questions.map((question, index) => `<p><b>${index + 1}.</b> ${question.text} <small>(${question.marks || ""})</small></p>`).join("");
    const popup = window.open("", "_blank");
    if (!popup) return;
    popup.document.write(`<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>${draft.title}</title>
      <style>body{font-family:Tahoma,sans-serif;padding:32px 36px 72px;position:relative}h1{margin:0 0 8px}footer{position:absolute;left:28px;bottom:18px;opacity:.25;font-size:22px;font-weight:700}</style></head>
      <body><small>EduCore</small><h1>${draft.title}</h1><p>${draft.instructions || ""}</p>${questions}<footer>EduCore</footer></body></html>`);
    popup.document.close();
    popup.print();
  };
  const printBubbles = () => {
    if (!draft) return;
    const sheets = students.map((student) => {
      const payload = student.qrPayload || `EDUCORE|${student.studentCode}|${student.id}`;
      return `<article class="sheet"><header><div><b>${student.fullName}</b><div>${student.studentCode}</div></div><img src="${qrImageUrl(payload, 110)}" alt="" /></header>
        <h2>${draft.title}</h2>${draft.questions.map((_, index) => `<div class="row">${index + 1} ○ أ ○ ب ○ ج ○ د</div>`).join("")}<footer>EduCore</footer></article>`;
    }).join("");
    const popup = window.open("", "_blank");
    if (!popup) return;
    popup.document.write(`<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>بابل شيت</title>
      <style>body{font-family:Tahoma,sans-serif;margin:0}.sheet{page-break-after:always;padding:28px;min-height:100vh;position:relative}header{display:flex;justify-content:space-between}.row{letter-spacing:8px;margin:10px 0}footer{position:absolute;left:24px;bottom:16px;opacity:.25;font-weight:700;font-size:22px}</style></head>
      <body>${sheets || "<p>أضف طلاب للمجموعة الأول.</p>"}</body></html>`);
    popup.document.close();
    popup.print();
  };
  return <div className="teacher-ai-grid">
    <section className="card ai-tool-card">
      <div className="tool-heading"><span className="tool-glyph">{icon("edit_note")}</span><div><h2>إنشاء امتحان</h2><p className="muted">المصادر اختيارية. لو المدرس مستقل المادة ثابتة ومش ظاهرة.</p></div></div>
      <form className="stack-form" onSubmit={(event) => { void generate(event); }}>
        {subject ? <input type="hidden" name="subject" value={subject} /> : null}
        <label className="field-label">موضوع الامتحان<input className="input" name="topic" placeholder="مثال: الباب الأول" required /></label>
        <div className="form-pair">
          <label className="field-label">عدد الأسئلة<input className="input" name="count" type="number" min="1" max="40" defaultValue="8" /></label>
          <label className="field-label">الدرجة الكلية<input className="input" name="marks" type="number" min="1" defaultValue="20" /></label>
        </div>
        <label className="field-label">تعليمات تظهر أول الورقة<textarea className="input textarea" name="instructions" placeholder="مثال: الزمن ساعة — الهاتف ممنوع" /></label>
        <details className="source-optional">
          <summary>رفع مذكرة إضافية</summary>
          <label className="source-drop"><input type="file" accept=".pdf,.docx,.txt,.md,.csv" multiple onChange={(event) => { void upload(event.target.files); event.currentTarget.value = ""; }} /><b>ارفع مذكرة</b></label>
          <p className="muted">{noteCount ? `${noteCount} مذكرة محفوظة للامتحان.` : "مفيش مذكرات محفوظة بعد."}</p>
        </details>
        <button className="button primary" type="submit" disabled={busy}>{icon("auto_awesome")} {busy ? "جاري التوليد…" : "ولّد الامتحان"}</button>
      </form>
      {error && <div className="inline-notice error-notice">{error}</div>}
    </section>
    <section className="card draft-preview">
      <div className="section-heading"><div><h2>شكل الورقة</h2></div>{draft && <div className="generated-account-actions"><button className="button secondary" type="button" onClick={printPaper}>PDF ورقي</button><button className="button primary" type="button" onClick={printBubbles}>بابل شيت + QR</button></div>}</div>
      {draft ? <><div className="draft-title"><small>EduCore</small><h3>{draft.title}</h3><p className="muted">{draft.instructions}</p></div>
        {draft.questions.map((question, index) => <div className="draft-question" key={index}><b>{index + 1}. {question.text}</b><span>{question.marks ? `${question.marks} درجة` : ""}</span></div>)}
      </> : <div className="empty-state">{icon("description")}<b>الامتحان هيظهر هنا</b></div>}
    </section>
  </div>;
}

export function AIAssistantPage({ role, userId, subject }: { role: Role; userId: string; subject?: string }) {
  const student = role === "student";
  const [tab, setTab] = useState<TabId>("chat");
  const tabs: { id: TabId; label: string; icon: string }[] = student
    ? [{ id: "chat", label: "مساعد ذكي", icon: "forum" }]
    : [{ id: "chat", label: "مساعد ذكي", icon: "forum" }, { id: "draft", label: "مسودة الامتحان", icon: "edit_note" }];
  return <div className={"ai-page gpt-shell" + (student ? " student-ai-page" : "")}>
    <PageHeader title={student ? "مساعد المذاكرة" : "مساعد المدرس"} description="المساعد بيستخدم مذكرات مجموعتك وبيانات حسابك تلقائي." />
    <div className="ai-tabs browser-tabs" role="tablist">{tabs.map((item) => <button key={item.id} className={"ai-tab" + (tab === item.id ? " active" : "")} role="tab" aria-selected={tab === item.id} onClick={() => setTab(item.id)}>{icon(item.icon)}{item.label}</button>)}</div>
    {tab === "chat" && <ChatTab key={`${userId}:${role}`} role={role} userId={userId} />}
    {tab === "draft" && <TeacherDraftTab subject={role === "solo" || role === "teacher" ? subject : undefined} />}
  </div>;
}
