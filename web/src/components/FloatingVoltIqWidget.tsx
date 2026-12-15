import { useEffect, useRef, useState, type FormEvent } from "react";
import { academicService, learningService } from "../services";
import { askFromSource } from "../lib/ai";
import type { GroupRecord } from "../services/api-types";
import type { Role } from "../types";

type ChatMessage = { from: "user" | "voltiq"; text: string; durationSec?: number; isError?: boolean };
type ChatSession = { id: string; title: string; messages: ChatMessage[]; updatedAt: string };

function readSessions(storageKey: string): ChatSession[] {
  try {
    const raw = localStorage.getItem(storageKey);
    if (!raw) return [];
    const parsed = JSON.parse(raw) as ChatSession[];
    return Array.isArray(parsed) ? parsed.filter((c) => c && typeof c.id === "string" && Array.isArray(c.messages)) : [];
  } catch {
    return [];
  }
}

export function FloatingVoltIqWidget({
  role,
  userId,
}: {
  role: Role;
  userId: string;
}) {
  // STRICT role access rule: only Center Director (admin), Independent Teacher (solo), and Student (student).
  if (role !== "admin" && role !== "solo" && role !== "student") {
    return null;
  }

  const isStudent = role === "student";
  const storageKey = `voltiq.chats.v2.${userId}.${role}`;
  const [open, setOpen] = useState(false);
  const [expanded, setExpanded] = useState(false);
  const [showHistory, setShowHistory] = useState(false);

  const [sessions, setSessions] = useState<ChatSession[]>(() => readSessions(storageKey));
  const [activeId, setActiveId] = useState(() => readSessions(storageKey)[0]?.id || crypto.randomUUID());
  const [input, setInput] = useState("");
  const [busy, setBusy] = useState(false);
  const [online, setOnline] = useState<boolean>(true);
  const [groups, setGroups] = useState<GroupRecord[]>([]);
  const [selectedGroupId, setSelectedGroupId] = useState("");
  const [copiedIdx, setCopiedIdx] = useState<number | null>(null);
  const endRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const loaded = readSessions(storageKey);
    setSessions(loaded);
    setActiveId(loaded[0]?.id || crypto.randomUUID());
  }, [storageKey]);

  useEffect(() => {
    try {
      localStorage.setItem(storageKey, JSON.stringify(sessions.slice(0, 20)));
    } catch { /* optional */ }
  }, [storageKey, sessions]);

  useEffect(() => {
    learningService.aiStatus().then((st) => setOnline(st.available)).catch(() => setOnline(false));
    academicService.groups(undefined, 50).then((p) => setGroups(p.items)).catch(() => undefined);
  }, []);

  useEffect(() => {
    const onOpenEvent = () => setOpen(true);
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape" && open) setOpen(false);
    };
    window.addEventListener("voltiq:open", onOpenEvent);
    window.addEventListener("keydown", onKeyDown);
    return () => {
      window.removeEventListener("voltiq:open", onOpenEvent);
      window.removeEventListener("keydown", onKeyDown);
    };
  }, [open]);

  const activeSession = sessions.find((s) => s.id === activeId);
  const messages = activeSession?.messages || [];

  useEffect(() => {
    if (open) endRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [messages.length, busy, open]);

  const starterPrompts = isStudent
    ? ["اشرحلي آخر درس ببساطة", "لمّحلي في فكرة من غير الإجابة", "اسألني سؤال مراجعة سريع"]
    : ["إيه وضع مجموعاتي النهاردة؟", "مين الطلاب اللي محتاجين متابعة؟", "اقترحلي خطة للحصة الجاية"];

  const appendMessage = (targetId: string, firstQuestion: string, msg: ChatMessage) => {
    const cleanTitle = firstQuestion.length > 36 ? `${firstQuestion.slice(0, 36)}…` : firstQuestion;
    setSessions((curr) => {
      const existing = curr.find((s) => s.id === targetId);
      const updated: ChatSession = existing
        ? { ...existing, messages: [...existing.messages, msg], updatedAt: new Date().toISOString() }
        : { id: targetId, title: cleanTitle, messages: [msg], updatedAt: new Date().toISOString() };
      return [updated, ...curr.filter((s) => s.id !== targetId)];
    });
  };

  const patchLastAssistantMessage = (targetId: string, patch: Partial<ChatMessage>) => {
    setSessions((curr) =>
      curr.map((s) => {
        if (s.id !== targetId || s.messages.length === 0) return s;
        const lastIdx = s.messages.length - 1;
        if (s.messages[lastIdx]?.from !== "voltiq") return s;
        const nextMsgs = [...s.messages];
        nextMsgs[lastIdx] = { ...nextMsgs[lastIdx], ...patch };
        return { ...s, messages: nextMsgs, updatedAt: new Date().toISOString() };
      }),
    );
  };

  const sendQuestion = async (raw: string) => {
    const question = raw.trim();
    if (!question || busy) return;
    const targetId = activeId;
    const historySnapshot = messages.slice(-4).map((m) => ({
      role: (m.from === "voltiq" ? "assistant" : "user") as "user" | "assistant",
      content: m.text.slice(0, 350),
    }));

    setInput("");
    setBusy(true);
    appendMessage(targetId, question, { from: "user", text: question });
    appendMessage(targetId, question, { from: "voltiq", text: "" });
    const started = performance.now();
    try {
      const grp = groups.find((g) => g.id === selectedGroupId);
      let streamed = "";
      try {
        streamed = await learningService.askStream(
          {
            question,
            subject: grp?.subject || "عام",
            groupId: selectedGroupId || undefined,
            history: historySnapshot,
          },
          (token) => {
            streamed += token;
            patchLastAssistantMessage(targetId, { text: streamed });
          },
        );
      } catch (streamErr) {
        if (streamed.trim()) {
          // Partial stream succeeded; finalize what arrived.
        } else {
          // Fallback once to standard non-stream endpoint if stream failed early
          const msg = streamErr instanceof Error ? streamErr.message : "";
          if (/انتهت جلستك|متاح فقط|FORBIDDEN/i.test(msg)) throw streamErr;
          streamed = await askFromSource({
            question,
            subject: grp?.subject || "عام",
            groupId: selectedGroupId || undefined,
            history: historySnapshot,
          });
        }
      }
      const durationSec = Number(((performance.now() - started) / 1000).toFixed(1));
      patchLastAssistantMessage(targetId, {
        text: streamed.trim() || "ممكن توضح سؤالك أكتر عشان أساعدك؟",
        durationSec,
      });
    } catch (cause) {
      patchLastAssistantMessage(targetId, {
        text: cause instanceof Error ? cause.message : "Volt IQ مشغول لحظة، جرّب تاني.",
        isError: true,
      });
    } finally {
      setBusy(false);
    }
  };

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    void sendQuestion(input);
  };

  const startNewChat = () => {
    setActiveId(crypto.randomUUID());
    setShowHistory(false);
  };

  return (
    <div className="voltiq-root" aria-live="polite">
      {open && (
        <section className={"voltiq-drawer" + (expanded ? " expanded" : "")} aria-label="Volt IQ المساعد التفاعلي">
          <header className="voltiq-header">
            <div className="voltiq-identity">
              <div className="voltiq-avatar-wrap">
                <img src="/volt-iq-ai-mark.png" alt="Volt IQ" />
                <span className={"voltiq-dot" + (online ? " on" : "")} />
              </div>
              <div>
                <b>Volt IQ</b>
                <small>{online ? "Volt IQ متصل معاك" : "جاري فحص الاتصال…"}</small>
              </div>
            </div>
            <div className="voltiq-head-actions">
              <button type="button" className="icon-button" title="محادثة جديدة" onClick={startNewChat}>
                <span className="ms" aria-hidden="true">add_comment</span>
              </button>
              <button type="button" className="icon-button" title="سجل المحادثات" onClick={() => setShowHistory((v) => !v)}>
                <span className="ms" aria-hidden="true">history</span>
              </button>
              <button type="button" className="icon-button" title={expanded ? "تصغير" : "توسيع"} onClick={() => setExpanded((v) => !v)}>
                <span className="ms" aria-hidden="true">{expanded ? "close_fullscreen" : "open_in_full"}</span>
              </button>
              <button type="button" className="icon-button" title="إغلاق" onClick={() => setOpen(false)}>
                <span className="ms" aria-hidden="true">close</span>
              </button>
            </div>
          </header>

          {groups.length > 0 && (
            <div className="voltiq-scope-bar">
              <span className="ms" aria-hidden="true" style={{ fontSize: "16px", color: "var(--accent)" }}>tune</span>
              <select className="voltiq-group-select" value={selectedGroupId} onChange={(e) => setSelectedGroupId(e.target.value)} aria-label="نطاق المجموعة">
                <option value="">كل المجموعات والبيانات المتاحة</option>
                {groups.map((g) => <option key={g.id} value={g.id}>مجموعة: {g.name}</option>)}
              </select>
            </div>
          )}

          {showHistory ? (
            <div className="voltiq-history">
              <div className="voltiq-history-head">
                <b>المحادثات السابقة ({sessions.length})</b>
                <button type="button" className="text-button" onClick={startNewChat}>محادثة جديدة</button>
              </div>
              {sessions.length ? sessions.map((s) => (
                <button
                  key={s.id}
                  type="button"
                  className={"voltiq-history-item" + (s.id === activeId ? " active" : "")}
                  onClick={() => { setActiveId(s.id); setShowHistory(false); }}
                >
                  <span className="ms" aria-hidden="true">chat_bubble_outline</span>
                  <span>{s.title}</span>
                </button>
              )) : <p className="muted" style={{ textAlign: "center", padding: "24px 0" }}>مفيش محادثات سابقة لسه.</p>}
            </div>
          ) : (
            <div className="voltiq-messages">
              {messages.length === 0 ? (
                <div className="voltiq-welcome">
                  <img src="/volt-iq-ai-mark.png" alt="Volt IQ" />
                  <b>أهلاً بك مع Volt IQ</b>
                  <p>{isStudent ? "اسألني في دروسك أو اطلب سؤال مراجعة في أي وقت وأنت جوه المنصة." : "أنا شغال معاك في الخلفية في كل صفحة — اسألني عن الطلاب، المجموعات، أو تلخيص المذكرات."}</p>
                  <div className="voltiq-chips">
                    {starterPrompts.map((p) => (
                      <button key={p} type="button" className="pill-btn" onClick={() => { void sendQuestion(p); }}>
                        {p}
                      </button>
                    ))}
                  </div>
                </div>
              ) : (
                messages.map((m, idx) => (
                  <div key={idx} className={"voltiq-msg " + m.from}>
                    <div className={"voltiq-bubble" + (m.isError ? " is-error" : "")}>
                      <div className="voltiq-msg-meta">
                        <b>{m.from === "user" ? "أنت" : "Volt IQ"}</b>
                        {m.durationSec !== undefined && <small>{m.durationSec} ث</small>}
                        {m.from === "voltiq" && !m.isError && m.text && (
                          <button
                            type="button"
                            className="voltiq-copy"
                            onClick={() => {
                              navigator.clipboard?.writeText(m.text).catch(() => undefined);
                              setCopiedIdx(idx);
                              setTimeout(() => setCopiedIdx(null), 1500);
                            }}
                          >
                            {copiedIdx === idx ? "تم النسخ ✓" : "نسخ"}
                          </button>
                        )}
                      </div>
                      <div className="voltiq-msg-text">{m.text || "Volt IQ بيكتب…"}</div>
                    </div>
                  </div>
                ))
              )}
              {busy && messages[messages.length - 1]?.from !== "voltiq" && (
                <div className="voltiq-msg voltiq">
                  <div className="voltiq-bubble is-typing">
                    <span>Volt IQ بيفكر…</span>
                  </div>
                </div>
              )}
              <div ref={endRef} />
            </div>
          )}

          <form className="voltiq-composer" onSubmit={handleSubmit}>
            <input
              className="input"
              placeholder={isStudent ? "اسأل Volt IQ في أي درس…" : "اسأل Volt IQ أي سؤال…"}
              value={input}
              onChange={(e) => setInput(e.target.value)}
              disabled={busy}
            />
            <button type="submit" className="button primary compact" disabled={busy || !input.trim()} aria-label="إرسال">
              <span className="ms" aria-hidden="true">send</span>
            </button>
          </form>
        </section>
      )}

      <button
        type="button"
        className={"voltiq-fab" + (open ? " is-open" : "")}
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
        title="Volt IQ — المساعد الذكي التفاعلي"
      >
        <img src="/volt-iq-ai-mark.png" alt="" />
        <span>Volt IQ</span>
        <span className={"voltiq-dot" + (online ? " on" : "")} />
      </button>
    </div>
  );
}
