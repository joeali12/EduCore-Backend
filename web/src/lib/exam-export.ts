import JSZip from "jszip";
import type { DraftExamQuestion, ExamQuestion, StudentRecord } from "../services/api-types";
import { qrImageUrl } from "./fuzzy";

export type PrintableQuestion = {
  text: string;
  marks?: number;
  questionType?: string;
  difficulty?: string;
  options?: string[];
  answerKey?: string | null;
};

export type ExamPrintMeta = {
  title: string;
  instructions?: string | null;
  subject?: string | null;
  groupName?: string | null;
  teacherName?: string | null;
  tenantName?: string | null;
  durationMinutes?: number;
  totalMarks?: number;
};

const DIFF_LABELS: Record<string, string> = {
  easy: "سهل",
  medium: "متوسط",
  hard: "صعب",
};

const CHOICE_LETTERS = ["أ", "ب", "ج", "د"];

function escHtml(value: string | null | undefined): string {
  return String(value ?? "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function escXml(value: string | null | undefined): string {
  return String(value ?? "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&apos;");
}

function docxParagraph(
  text: string,
  opts?: { bold?: boolean; italic?: boolean; size?: number; color?: string; align?: "right" | "left" | "center"; spaceAfter?: number },
): string {
  const jc = opts?.align || "right";
  const sz = opts?.size ?? 22;
  const after = opts?.spaceAfter ?? 120;
  const rPr = [
    `<w:rtl/>`,
    `<w:rFonts w:ascii="Calibri" w:hAnsi="Calibri" w:cs="Arial"/>`,
    `<w:sz w:val="${sz}"/><w:szCs w:val="${sz}"/>`,
    opts?.bold ? `<w:b/><w:bCs/>` : "",
    opts?.italic ? `<w:i/><w:iCs/>` : "",
    opts?.color ? `<w:color w:val="${opts.color}"/>` : "",
  ].join("");

  return `<w:p><w:pPr><w:bidi/><w:jc w:val="${jc}"/><w:spacing w:after="${after}" w:line="300" w:lineRule="auto"/></w:pPr><w:r><w:rPr>${rPr}</w:rPr><w:t xml:space="preserve">${escXml(text)}</w:t></w:r></w:p>`;
}

export async function exportExamDocxClient(
  questions: (PrintableQuestion | ExamQuestion | DraftExamQuestion)[],
  meta: ExamPrintMeta,
  includeAnswerKey = false,
): Promise<void> {
  const totalMarks = meta.totalMarks ?? questions.reduce((s, q) => s + Number(q.marks || 0), 0);
  const bodyParts: string[] = [];

  bodyParts.push(
    docxParagraph(
      `${meta.tenantName || "EduCore"} · ${meta.subject || "امتحان"} · ${meta.groupName || ""}`.replace(/\s+·\s+$/, ""),
      { bold: true, size: 20, color: "4D57D0", align: "center", spaceAfter: 60 },
    ),
  );
  bodyParts.push(docxParagraph(meta.title || "امتحان", { bold: true, size: 34, color: "1C2148", align: "center", spaceAfter: 80 }));
  bodyParts.push(
    docxParagraph(
      `الدرجة الكلية: ${totalMarks} درجة   |   الزمن: ${meta.durationMinutes ?? Math.max(15, questions.length * 5)} دقيقة   |   المعلم: ${meta.teacherName || "المدرس"}`,
      { size: 20, color: "475569", align: "center", spaceAfter: 100 },
    ),
  );
  bodyParts.push(
    docxParagraph(
      "اسم الطالب: _______________________________________    كود الطالب / اليوزر نيم: _______________________",
      { bold: true, size: 22, color: "1C2148", spaceAfter: 100 },
    ),
  );

  if (meta.instructions) {
    bodyParts.push(docxParagraph(`تعليمات الامتحان: ${meta.instructions}`, { italic: true, size: 20, color: "334155", spaceAfter: 120 }));
  }

  bodyParts.push(docxParagraph("─────────────────────────────────────────────────────────────────────────", { size: 18, color: "CBD5E1", spaceAfter: 140 }));

  questions.forEach((q, idx) => {
    const qType = (q as PrintableQuestion).questionType || "short_answer";
    const diff = DIFF_LABELS[(q as PrintableQuestion).difficulty || "medium"] || "متوسط";
    const options = (q as PrintableQuestion).options || [];
    bodyParts.push(
      docxParagraph(`${idx + 1}. ${q.text}   (${q.marks ?? 1} درجة · ${diff})`, {
        bold: true,
        size: 24,
        color: "111827",
        spaceAfter: 80,
      }),
    );

    if (options.length > 0) {
      const rendered = options
        .map((opt, i) => `○ (${CHOICE_LETTERS[i] ?? i + 1}) ${opt}`)
        .join("     ");
      bodyParts.push(docxParagraph(`   ${rendered}`, { size: 22, color: "1E293B", spaceAfter: 80 }));
    } else if (qType === "true_false") {
      bodyParts.push(docxParagraph("   ○ (أ) صح       ○ (ب) خطأ", { size: 22, color: "1E293B", spaceAfter: 80 }));
    } else {
      const lines = qType === "essay" ? 3 : 2;
      for (let line = 0; line < lines; line += 1) {
        bodyParts.push(docxParagraph("   ____________________________________________________________________", { size: 22, color: "94A3B8", spaceAfter: 60 }));
      }
    }

    if (includeAnswerKey && (q as PrintableQuestion).answerKey) {
      bodyParts.push(docxParagraph(`   [نموذج الإجابة]: ${(q as PrintableQuestion).answerKey}`, { italic: true, size: 20, color: "15803D", spaceAfter: 100 }));
    }
  });

  bodyParts.push(docxParagraph("EduCore · VOLTIQ — نظام الامتحانات الذكي", { italic: true, size: 18, color: "94A3B8", align: "left", spaceAfter: 40 }));

  const documentXml = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
  <w:body>
    ${bodyParts.join("\n    ")}
    <w:sectPr>
      <w:bidi/>
      <w:pgSz w:w="11906" w:h="16838"/>
      <w:pgMar w:top="850" w:right="850" w:bottom="850" w:left="850"/>
      <w:pgBorders w:offsetFrom="page">
        <w:top w:val="double" w:sz="12" w:space="18" w:color="1C2148"/>
        <w:left w:val="double" w:sz="12" w:space="18" w:color="1C2148"/>
        <w:bottom w:val="double" w:sz="12" w:space="18" w:color="1C2148"/>
        <w:right w:val="double" w:sz="12" w:space="18" w:color="1C2148"/>
      </w:pgBorders>
    </w:sectPr>
  </w:body>
</w:document>`;

  const contentTypesXml = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
  <Default Extension="xml" ContentType="application/xml"/>
  <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
</Types>`;

  const relsXml = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
</Relationships>`;

  const zip = new JSZip();
  zip.file("[Content_Types].xml", contentTypesXml);
  zip.file("_rels/.rels", relsXml);
  zip.file("word/document.xml", documentXml);
  const blob = await zip.generateAsync({ type: "blob" });

  const safeTitle = (meta.title || "exam").replace(/[^\w\u0600-\u06FF-]+/g, "_").slice(0, 60);
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement("a");
  anchor.href = url;
  anchor.download = `${safeTitle || "exam"}${includeAnswerKey ? "-answer-key" : ""}.docx`;
  anchor.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export function printUniversityExamBooklet(
  questions: (PrintableQuestion | ExamQuestion | DraftExamQuestion)[],
  students: StudentRecord[],
  meta: ExamPrintMeta,
  includeAnswerKey = false,
): boolean {
  const popup = window.open("", "_blank");
  if (!popup) return false;

  const totalMarks = meta.totalMarks ?? questions.reduce((s, q) => s + Number(q.marks || 0), 0);
  const duration = meta.durationMinutes ?? Math.max(15, questions.length * 5);
  const today = new Intl.DateTimeFormat("ar-EG", { dateStyle: "medium" }).format(new Date());

  const copies: { student: StudentRecord | null; index: number }[] =
    students.length > 0
      ? students.map((student, index) => ({ student, index }))
      : [{ student: null, index: 0 }];

  const renderQuestions = () =>
    questions
      .map((q, idx) => {
        const qType = (q as PrintableQuestion).questionType || "short_answer";
        const diff = DIFF_LABELS[(q as PrintableQuestion).difficulty || "medium"] || "متوسط";
        const options = (q as PrintableQuestion).options || [];
        const answerKey = (q as PrintableQuestion).answerKey;

        let bodyHtml = "";
        if (options.length > 0) {
          bodyHtml = `<div class="mcq-grid">${options
            .map(
              (opt, i) =>
                `<div class="mcq-opt"><span class="bubble">${CHOICE_LETTERS[i] ?? i + 1}</span><span>${escHtml(opt)}</span></div>`,
            )
            .join("")}</div>`;
        } else if (qType === "true_false") {
          bodyHtml = `<div class="tf-row"><div class="mcq-opt"><span class="bubble">أ</span><span>صح</span></div><div class="mcq-opt"><span class="bubble">ب</span><span>خطأ</span></div></div>`;
        } else {
          const lineCount = qType === "essay" ? 3 : 2;
          bodyHtml = `<div class="ruled-box">${Array.from({ length: lineCount })
            .map(() => `<div class="ruled-line"></div>`)
            .join("")}</div>`;
        }

        const keyHtml =
          includeAnswerKey && answerKey
            ? `<div class="answer-key-note">الإجابة النموذجية: ${escHtml(answerKey)}</div>`
            : "";

        return `<article class="q-item">
          <div class="q-head">
            <span class="q-num">${idx + 1}</span>
            <div class="q-text">${escHtml(q.text)}</div>
            <div class="q-badges"><span class="q-diff">${diff}</span><span class="q-mark">${q.marks ?? 1} د</span></div>
          </div>
          ${bodyHtml}
          ${keyHtml}
        </article>`;
      })
      .join("");

  const questionsHtml = renderQuestions();
  const logoUrl = `${window.location.origin}/educore-mark.png`;
  const sheetsHtml = copies
    .map(({ student, index }) => {
      const payload = student
        ? student.qrPayload || `EDUCORE|${student.studentCode}|${student.id}`
        : `EDUCORE|TEMPLATE|${meta.title}`;
      const studentBlock = student
        ? `<div class="student-card">
            <div class="student-fields">
              <div><small>اسم الطالب</small><b>${escHtml(student.fullName)}</b></div>
              <div><small>اليوزر نيم / الكود</small><code dir="ltr">${escHtml(student.studentCode)}</code></div>
              <div><small>المجموعة</small><b>${escHtml(meta.groupName || student.groupName || "—")}</b></div>
              <div><small>نسخة رقم</small><b>${index + 1} من ${copies.length}</b></div>
            </div>
            <div class="qr-box"><img src="${qrImageUrl(payload, 92)}" alt="QR الطالب" /><span>${escHtml(student.studentCode)}</span></div>
          </div>`
        : `<div class="student-card">
            <div class="student-fields">
              <div><small>اسم الطالب</small><b>__________________________</b></div>
              <div><small>اليوزر نيم / الكود</small><b>______________</b></div>
              <div><small>المجموعة</small><b>${escHtml(meta.groupName || "—")}</b></div>
              <div><small>نموذج</small><b>طباعة عامة</b></div>
            </div>
            <div class="qr-box"><img src="${qrImageUrl(payload, 92)}" alt="QR" /><span>EduCore</span></div>
          </div>`;

      return `<section class="exam-sheet">
        <div class="outer-frame">
          <div class="inner-frame">
            <header class="univ-header">
              <div class="univ-brand">
                <div class="crest"><img src="${logoUrl}" alt="EduCore" /></div>
                <div>
                  <span class="center-tag">${escHtml(meta.tenantName || "EduCore")}</span>
                  <h1>${escHtml(meta.title || "امتحان تقييمي")}</h1>
                  <div class="meta-line">
                    <span>المادة: <b>${escHtml(meta.subject || "عام")}</b></span>
                    <span>الزمن: <b>${duration} دقيقة</b></span>
                    <span>الدرجة الكلية: <b>${totalMarks} درجة</b></span>
                    <span>التاريخ: <b>${today}</b></span>
                  </div>
                </div>
              </div>
              ${meta.teacherName ? `<div class="teacher-tag">إعداد: <b>${escHtml(meta.teacherName)}</b></div>` : ""}
            </header>

            ${studentBlock}
            ${meta.instructions ? `<div class="instr-bar"><b>تعليمات:</b> ${escHtml(meta.instructions)}</div>` : ""}

            <main class="questions-wrap">${questionsHtml}</main>

            <footer class="sheet-footer">
              <span class="footer-right">توقيع المصحح: ________________ · الدرجة: _____ / ${totalMarks}</span>
              <span class="footer-left-brand"><img src="${logoUrl}" alt="" /> EduCore · VOLTIQ — نظام الامتحانات الذكي</span>
            </footer>
          </div>
        </div>
      </section>`;
    })
    .join("");

  popup.document.write(`<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
  <meta charset="utf-8" />
  <title>${escHtml(meta.title || "ورقة امتحان")}</title>
  <link href="https://fonts.googleapis.com/css2?family=Cairo:wght@600;700;800&family=IBM+Plex+Sans+Arabic:wght@400;500;600;700&display=swap" rel="stylesheet" />
  <style>
    @page { size: A4 portrait; margin: 8mm; }
    * { box-sizing: border-box; }
    body { margin: 0; font-family: "IBM Plex Sans Arabic", Tahoma, sans-serif; color: #111827; background: #e5e7eb; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
    .print-bar { position: sticky; top: 0; z-index: 10; display: flex; justify-content: space-between; align-items: center; padding: 10px 20px; background: #141834; color: #fff; font-size: 13px; }
    .print-bar button { padding: 8px 16px; border: 0; border-radius: 8px; background: #f2bd58; color: #141834; font-weight: 700; cursor: pointer; font-family: inherit; }
    .exam-sheet { width: 210mm; min-height: 281mm; margin: 12px auto; padding: 8mm; background: #fff; box-shadow: 0 8px 28px rgba(15, 23, 42, .12); page-break-after: always; }
    .exam-sheet:last-child { page-break-after: auto; }
    .outer-frame { border: 2.5px solid #141834; padding: 3px; min-height: 265mm; display: flex; }
    .inner-frame { border: 1px solid #525ee6; padding: 14px 16px 12px; width: 100%; display: flex; flex-direction: column; }
    .univ-header { display: flex; justify-content: space-between; align-items: flex-start; gap: 12px; padding-bottom: 10px; border-bottom: 2px solid #141834; }
    .univ-brand { display: flex; align-items: center; gap: 12px; }
    .crest { width: 54px; height: 54px; border-radius: 12px; background: #ffffff; display: grid; place-items: center; flex: none; border: 2px solid #141834; padding: 5px; box-shadow: 0 3px 10px rgba(20,24,52,.12); }
    .crest img { width: 100%; height: 100%; object-fit: contain; display: block; }
    .center-tag { font-size: 11px; font-weight: 700; color: #414cc9; letter-spacing: .02em; }
    .univ-header h1 { margin: 2px 0 4px; font: 800 20px/1.3 "Cairo", sans-serif; color: #141834; }
    .meta-line { display: flex; flex-wrap: wrap; gap: 12px; font-size: 11px; color: #475569; }
    .teacher-tag { padding: 5px 10px; border: 1px solid #cbd5e1; border-radius: 8px; font-size: 11px; background: #f8fafc; white-space: nowrap; }
    .student-card { margin-top: 10px; display: flex; justify-content: space-between; align-items: center; gap: 12px; padding: 9px 12px; border: 1.5px solid #141834; border-radius: 8px; background: #f8fafc; }
    .student-fields { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 6px 18px; flex: 1; }
    .student-fields small { display: block; font-size: 10px; color: #64748b; }
    .student-fields b, .student-fields code { font-size: 13px; color: #0f172a; }
    .qr-box { display: grid; justify-items: center; gap: 2px; padding: 4px 6px; border: 1px solid #cbd5e1; border-radius: 6px; background: #fff; }
    .qr-box img { width: 66px; height: 66px; display: block; }
    .qr-box span { font: 700 9px ui-monospace, monospace; color: #475569; }
    .instr-bar { margin-top: 8px; padding: 6px 10px; border-inline-start: 3px solid #414cc9; background: #f1f5f9; font-size: 11px; border-radius: 4px; }
    .questions-wrap { margin-top: 10px; display: grid; gap: 10px; flex: 1; align-content: start; }
    .q-item { padding: 8px 10px; border: 1px solid #e2e8f0; border-radius: 8px; break-inside: avoid; }
    .q-head { display: flex; align-items: flex-start; gap: 8px; }
    .q-num { width: 24px; height: 24px; border-radius: 6px; background: #141834; color: #fff; display: grid; place-items: center; font: 700 12px "Cairo", sans-serif; flex: none; }
    .q-text { flex: 1; font-size: 13px; font-weight: 600; line-height: 1.55; }
    .q-badges { display: flex; gap: 4px; flex: none; }
    .q-diff { padding: 2px 7px; border-radius: 999px; font-size: 10px; font-weight: 700; background: #eef2ff; color: #3730a3; }
    .q-mark { padding: 2px 7px; border-radius: 999px; font-size: 10px; font-weight: 700; background: #f1f5f9; color: #0f172a; }
    .mcq-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 6px 14px; margin-top: 8px; padding-inline-start: 32px; }
    .tf-row { display: flex; gap: 28px; margin-top: 8px; padding-inline-start: 32px; }
    .mcq-opt { display: flex; align-items: center; gap: 7px; font-size: 12px; }
    .bubble { width: 20px; height: 20px; border: 1.5px solid #141834; border-radius: 50%; display: grid; place-items: center; font-size: 10px; font-weight: 700; flex: none; }
    .ruled-box { margin-top: 8px; padding-inline-start: 32px; display: grid; gap: 15px; }
    .ruled-line { height: 1px; border-bottom: 1px dashed #94a3b8; width: 100%; }
    .answer-key-note { margin-top: 6px; padding: 4px 8px; background: #ecfdf5; color: #065f46; border-radius: 4px; font-size: 11px; font-weight: 600; }
    .sheet-footer { margin-top: 12px; padding-top: 8px; border-top: 1px solid #cbd5e1; display: flex; justify-content: space-between; align-items: center; font-size: 11px; color: #475569; }
    .footer-left-brand { display: inline-flex; align-items: center; gap: 6px; font: 700 11px "Cairo", sans-serif; color: #141834; opacity: .82; letter-spacing: .02em; }
    .footer-left-brand img { width: 16px; height: 16px; object-fit: contain; }
    @media print {
      body { background: #fff; }
      .print-bar { display: none; }
      .exam-sheet { width: auto; margin: 0; padding: 0; box-shadow: none; min-height: 277mm; }
    }
  </style>
</head>
<body>
  <div class="print-bar">
    <span>جاهز للطباعة: <b>${copies.length}</b> ${copies.length === 1 ? "ورقة" : "ورقة مخصصة بالاسم والكود وQR كل طالب"}</span>
    <button type="button" onclick="window.print()">طباعة / حفظ PDF</button>
  </div>
  ${sheetsHtml}
  <script>window.addEventListener("load", () => setTimeout(() => window.print(), 350));</script>
</body>
</html>`);
  popup.document.close();
  return true;
}

export function printBrandedReceipt(data: {
  receiptNumber: string;
  studentName: string;
  studentCode: string;
  studentPhone?: string | null;
  groupName?: string | null;
  subjectName?: string | null;
  collectorName: string;
  tenantName?: string | null;
  amount: number;
  qrPayload?: string | null;
}): boolean {
  const popup = window.open("", "_blank");
  if (!popup) return false;

  const now = new Date();
  const dateText = new Intl.DateTimeFormat("ar-EG", { dateStyle: "medium", timeStyle: "short" }).format(now);
  const qrPayload = data.qrPayload || `EDUCORE|RECEIPT|${data.receiptNumber}|${data.studentCode}|${data.amount}`;
  const logoUrl = `${window.location.origin}/educore-mark.png`;

  popup.document.write(`<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
  <meta charset="utf-8" />
  <title>إيصال تحصيل - ${escHtml(data.studentName)}</title>
  <link href="https://fonts.googleapis.com/css2?family=Cairo:wght@600;700;800&family=IBM+Plex+Sans+Arabic:wght@400;500;600;700&display=swap" rel="stylesheet" />
  <style>
    @page { size: A5 portrait; margin: 10mm; }
    * { box-sizing: border-box; }
    body { margin: 0; padding: 20px; font-family: "IBM Plex Sans Arabic", Tahoma, sans-serif; background: #eef0f6; color: #111827; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
    .receipt-card { max-width: 520px; margin: 0 auto; border-radius: 16px; overflow: hidden; border: 1.5px solid #cbd5e1; background: #fff; box-shadow: 0 18px 42px rgba(17, 24, 39, .14); }
    .r-head { background: linear-gradient(135deg, #141834 0%, #242a5c 100%); color: #fff; padding: 18px 20px; display: flex; justify-content: space-between; align-items: center; border-bottom: 4px solid #f2bd58; }
    .r-brand { display: flex; align-items: center; gap: 11px; }
    .r-logo { width: 46px; height: 46px; border-radius: 12px; background: #ffffff; display: grid; place-items: center; padding: 5px; border: 2px solid #f2bd58; }
    .r-logo img { width: 100%; height: 100%; object-fit: contain; display: block; }
    .r-brand h1 { margin: 0; font: 800 18px/1.2 "Cairo", sans-serif; }
    .r-brand small { color: #cbd5e1; font-size: 11px; }
    .r-meta-top { text-align: end; font-size: 11px; color: #e2e8f0; }
    .r-meta-top b { display: block; color: #f2bd58; font-size: 13px; font-family: ui-monospace, monospace; }
    .r-body { padding: 18px 20px; position: relative; }
    .r-stamp { position: absolute; top: 18px; left: 20px; padding: 5px 12px; border: 2.5px solid #16a34a; border-radius: 8px; color: #15803d; background: #dcfce7; font: 700 13px "Cairo", sans-serif; transform: rotate(-10deg); }
    .r-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 10px 16px; margin-bottom: 16px; }
    .r-cell { padding: 8px 10px; border-radius: 8px; background: #f8fafc; border: 1px solid #e2e8f0; }
    .r-cell small { display: block; font-size: 10px; color: #64748b; }
    .r-cell b { font-size: 13px; color: #0f172a; }
    .r-amount-box { display: flex; justify-content: space-between; align-items: center; padding: 14px 16px; border-radius: 12px; background: linear-gradient(120deg, #eef2ff 0%, #f8fafc 100%); border: 1.5px solid #414cc9; }
    .r-amount-box span { font-size: 12px; font-weight: 700; color: #312e81; }
    .r-amount-box strong { font: 800 26px "Cairo", sans-serif; color: #141834; }
    .r-foot { display: flex; justify-content: space-between; align-items: center; margin-top: 16px; padding-top: 12px; border-top: 1px dashed #cbd5e1; font-size: 11px; color: #64748b; }
    .r-foot img { width: 54px; height: 54px; border: 1px solid #e2e8f0; border-radius: 6px; padding: 2px; background: #fff; }
    @media print {
      body { background: #fff; padding: 0; }
      .receipt-card { box-shadow: none; border-color: #141834; max-width: 100%; }
    }
  </style>
</head>
<body>
  <article class="receipt-card">
    <header class="r-head">
      <div class="r-brand">
        <div class="r-logo"><img src="${logoUrl}" alt="EduCore" /></div>
        <div>
          <h1>إيصال تحصيل رسمي</h1>
          <small>${escHtml(data.tenantName || "EduCore التعليمية")}</small>
        </div>
      </div>
      <div class="r-meta-top">
        <b>#${escHtml(data.receiptNumber)}</b>
        <span>${dateText}</span>
      </div>
    </header>
    <div class="r-body">
      <div class="r-stamp">تم السداد</div>
      <div class="r-grid">
        <div class="r-cell"><small>اسم الطالب</small><b>${escHtml(data.studentName)}</b></div>
        <div class="r-cell"><small>كود الطالب</small><b dir="ltr">${escHtml(data.studentCode)}</b></div>
        <div class="r-cell"><small>المجموعة</small><b>${escHtml(data.groupName || "—")}</b></div>
        <div class="r-cell"><small>المادة</small><b>${escHtml(data.subjectName || "عام")}</b></div>
        <div class="r-cell"><small>التليفون</small><b dir="ltr">${escHtml(data.studentPhone || "—")}</b></div>
        <div class="r-cell"><small>المستلم</small><b>${escHtml(data.collectorName)}</b></div>
      </div>
      <div class="r-amount-box">
        <span>إجمالي المبلغ المحصّل</span>
        <strong>${Number(data.amount).toLocaleString("ar-EG")} ج.م</strong>
      </div>
      <footer class="r-foot">
        <div>
          <div><b>EduCore · VOLTIQ</b></div>
          <div>يُعتمد هذا الإيصال كإثبات سداد إلكتروني.</div>
        </div>
        <img src="${qrImageUrl(qrPayload, 90)}" alt="QR الإيصال" />
      </footer>
    </div>
  </article>
  <script>window.addEventListener("load", () => setTimeout(() => window.print(), 280));</script>
</body>
</html>`);
  popup.document.close();
  return true;
}

const AR_DIFF_MAP: Record<string, string> = {
  "سهل": "easy",
  "متوسط": "medium",
  "صعب": "hard",
  easy: "easy",
  medium: "medium",
  hard: "hard",
};

export async function parseExamDocxFile(
  file: File,
): Promise<{ title: string; instructions: string; questions: PrintableQuestion[] }> {
  const zip = await JSZip.loadAsync(file);
  const docEntry = zip.file("word/document.xml");
  if (!docEntry) {
    throw new Error("الملف لا يحتوي على مستند Word صالح (.docx).");
  }

  const xmlText = await docEntry.async("string");
  const parser = new DOMParser();
  const xml = parser.parseFromString(xmlText, "application/xml");
  const pNodes = Array.from(xml.getElementsByTagNameNS("*", "p"));

  const paragraphs = pNodes
    .map((p) =>
      Array.from(p.getElementsByTagNameNS("*", "t"))
        .map((t) => t.textContent ?? "")
        .join("")
        .trim(),
    )
    .filter((line) => Boolean(line));

  let title = "";
  let instructions = "";
  const questions: PrintableQuestion[] = [];
  let current: PrintableQuestion | null = null;

  const isBoilerplate = (line: string) =>
    /^(اسم الطالب|الدرجة الكلية:|EduCore · VOLTIQ|─+|_+)$/i.test(line) ||
    /^الإجابة:\s*_+/.test(line);

  for (const rawLine of paragraphs) {
    const line = rawLine.replace(/\s+/g, " ").trim();
    if (!line || isBoilerplate(line)) continue;

    if (!title && !/^\d+\s*[.)\-–:]/.test(line) && !/·/.test(line)) {
      title = line;
      continue;
    }

    if (/^(تعليمات الامتحان|تعليمات)\s*[:：]/.test(line)) {
      instructions = line.replace(/^(تعليمات الامتحان|تعليمات)\s*[:：]\s*/, "").trim();
      continue;
    }

    const ansMatch = line.match(/^(?:\[?نموذج الإجابة\]?|الإجابة النموذجية|الإجابة الصحيحة|الإجابة)\s*[:：]\s*(.+)$/);
    if (ansMatch && current) {
      if (!/^_+$/.test(ansMatch[1].trim())) {
        current.answerKey = ansMatch[1].trim();
      }
      continue;
    }

    const qMatch = line.match(/^(\d+)\s*[.)\-–:]\s*(.+)$/);
    if (qMatch) {
      let qBody = qMatch[2].trim();
      let marks = 2;
      let difficulty = "medium";

      const metaMatch = qBody.match(/\(\s*(\d+(?:\.\d+)?)\s*(?:درجة|د)?(?:\s*·\s*(سهل|متوسط|صعب|easy|medium|hard))?\s*\)\s*$/i);
      if (metaMatch) {
        marks = Math.max(0.5, Number(metaMatch[1]) || 2);
        if (metaMatch[2]) {
          difficulty = AR_DIFF_MAP[metaMatch[2].toLowerCase()] || "medium";
        }
        qBody = qBody.slice(0, metaMatch.index).trim();
      }

      if (current) questions.push(current);
      current = {
        text: qBody,
        marks,
        difficulty,
        questionType: "short_answer",
        options: [],
        answerKey: null,
      };
      continue;
    }

    if (current) {
      // Check inline multiple choices generated by Educore Word export: "○ (أ) ... ○ (ب) ..."
      if (line.includes("○")) {
        const inlineParts = line
          .split("○")
          .map((part) => part.replace(/^\s*\(?[أابجدهـA-D1-4]\)?[\s.)\-–]*/, "").trim())
          .filter(Boolean);
        if (inlineParts.length > 0) {
          current.options = [...(current.options || []), ...inlineParts].slice(0, 4);
          if (current.options.length === 2 && current.options.includes("صح") && current.options.includes("خطأ")) {
            current.questionType = "true_false";
          } else {
            current.questionType = "mcq";
          }
          continue;
        }
      }

      const optMatch = line.match(/^(?:\(?([أابجدهـA-Da-d])\)?[\s.)\-–]+|[-•*]\s+)(.+)$/);
      if (optMatch) {
        current.options = [...(current.options || []), optMatch[2].trim()].slice(0, 4);
        if (current.options.length === 2 && current.options.includes("صح") && current.options.includes("خطأ")) {
          current.questionType = "true_false";
        } else {
          current.questionType = "mcq";
        }
        continue;
      }
    }
  }

  if (current) questions.push(current);

  if (questions.length === 0) {
    throw new Error("لم يتم العثور على أسئلة مرقّمة داخل ملف Word (مثال: 1. نص السؤال).");
  }

  // Infer essay type when there are no options and question asks for explanation
  for (const q of questions) {
    if ((!q.options || q.options.length === 0) && q.questionType !== "true_false") {
      q.questionType = /(اشرح|علل|قارن|ناقش|اذكر بالتفصيل|وضّح)/i.test(q.text) ? "essay" : "short_answer";
    }
  }

  const fallbackTitle = file.name.replace(/\.docx$/i, "").trim() || "امتحان مستورد من Word";
  return {
    title: title || fallbackTitle,
    instructions,
    questions,
  };
}

export function printTeacherSettlementSlip(data: {
  teacherName: string;
  teacherEmail: string;
  tenantName?: string | null;
  commissionPct: number;
  groups: { name: string; subject: string | null; students: number; monthlyFee: number; gross: number }[];
  grossTotal: number;
  centerShare: number;
  teacherNet: number;
}): boolean {
  const popup = window.open("", "_blank");
  if (!popup) return false;

  const logoUrl = `${window.location.origin}/educore-mark.png`;
  const dateText = new Intl.DateTimeFormat("ar-EG", { dateStyle: "long" }).format(new Date());
  const rowsHtml = data.groups
    .map(
      (g) => `<tr>
        <td><b>${escHtml(g.name)}</b></td>
        <td>${escHtml(g.subject || "عام")}</td>
        <td>${g.students} طالب</td>
        <td>${g.monthlyFee.toLocaleString("ar-EG")} ج.م</td>
        <td><b>${g.gross.toLocaleString("ar-EG")} ج.م</b></td>
      </tr>`,
    )
    .join("");

  popup.document.write(`<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
  <meta charset="utf-8" />
  <title>كشف تسوية حساب — ${escHtml(data.teacherName)}</title>
  <link href="https://fonts.googleapis.com/css2?family=Cairo:wght@600;700;800&family=IBM+Plex+Sans+Arabic:wght@400;600;700&display=swap" rel="stylesheet" />
  <style>
    @page { size: A4 portrait; margin: 12mm; }
    * { box-sizing: border-box; }
    body { margin: 0; font-family: "IBM Plex Sans Arabic", Tahoma, sans-serif; color: #171e3a; background: #fff; padding: 18px; }
    .head { display: flex; justify-content: space-between; align-items: center; padding-bottom: 14px; border-bottom: 2.5px solid #141834; margin-bottom: 16px; }
    .brand { display: flex; align-items: center; gap: 12px; }
    .brand img { width: 48px; height: 48px; object-fit: contain; border: 1.5px solid #141834; border-radius: 12px; padding: 4px; }
    .brand h1 { margin: 0; font: 800 20px "Cairo", sans-serif; color: #141834; }
    .brand small { color: #646c8a; font-size: 12px; }
    .meta { font-size: 12px; text-align: end; color: #475569; }
    .info { display: grid; grid-template-columns: repeat(2, 1fr); gap: 10px; margin-bottom: 16px; padding: 12px; border: 1px solid #cbd5e1; border-radius: 10px; background: #f8fafc; font-size: 13px; }
    table { width: 100%; border-collapse: collapse; margin-bottom: 16px; }
    th, td { border: 1px solid #cbd5e1; padding: 9px 10px; font-size: 13px; text-align: right; }
    th { background: #141834; color: #fff; font-weight: 700; }
    .totals { display: grid; grid-template-columns: repeat(3, 1fr); gap: 10px; margin-top: 12px; }
    .t-box { padding: 12px; border: 1px solid #cbd5e1; border-radius: 10px; background: #f8fafc; }
    .t-box.net { background: #ecfdf5; border-color: #16a34a; }
    .t-box small { display: block; font-size: 11px; color: #64748b; }
    .t-box strong { font: 800 20px "Cairo", sans-serif; }
    .foot { margin-top: 28px; display: flex; justify-content: space-between; font-size: 12px; color: #64748b; }
  </style>
</head>
<body>
  <header class="head">
    <div class="brand">
      <img src="${logoUrl}" alt="EduCore" />
      <div>
        <h1>كشف حساب وتسوية مدرس</h1>
        <small>${escHtml(data.tenantName || "EduCore التعليمية")}</small>
      </div>
    </div>
    <div class="meta"><div>التاريخ: <b>${dateText}</b></div><div>نسبة السنتر: <b>${data.commissionPct}%</b></div></div>
  </header>
  <section class="info">
    <div>اسم المدرس: <b>${escHtml(data.teacherName)}</b></div>
    <div>البريد: <b dir="ltr">${escHtml(data.teacherEmail)}</b></div>
  </section>
  <table>
    <thead><tr><th>المجموعة</th><th>المادة</th><th>عدد الطلاب</th><th>الاشتراك الشهري</th><th>الإجمالي التقديري</th></tr></thead>
    <tbody>${rowsHtml || '<tr><td colspan="5">لا توجد مجموعات مربوطة بالمدرس.</td></tr>'}</tbody>
  </table>
  <section class="totals">
    <div class="t-box"><small>إجمالي إيراد المجموعات</small><strong>${data.grossTotal.toLocaleString("ar-EG")} ج.م</strong></div>
    <div class="t-box"><small>حصة السنتر (${data.commissionPct}%)</small><strong>${data.centerShare.toLocaleString("ar-EG")} ج.م</strong></div>
    <div class="t-box net"><small>صافي مستحقات المدرس</small><strong>${data.teacherNet.toLocaleString("ar-EG")} ج.م</strong></div>
  </section>
  <footer class="foot"><span>توقيع المحاسب / الإدارة: ___________________</span><span>توقيع المدرس بالاستلام: ___________________</span></footer>
  <script>window.addEventListener("load", () => setTimeout(() => window.print(), 280));</script>
</body>
</html>`);
  popup.document.close();
  return true;
}
