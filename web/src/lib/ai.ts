import { academicService, learningService } from "../services";

export type ParsedExam = {
  title: string;
  instructions: string;
  groundedInNotes?: boolean;
  questions: {
    text: string;
    marks?: number;
    questionType?: string;
    difficulty?: string;
    options?: string[];
    answerKey?: string | null;
  }[];
};

export function parseJobOutput(raw: string | null | undefined): ParsedExam {
  let value: unknown = raw;
  if (typeof value === "string") {
    try { value = JSON.parse(value); } catch { value = {}; }
  }
  const object = (value && typeof value === "object" ? value : {}) as Record<string, unknown>;
  const questions = Array.isArray(object.questions) ? object.questions as ParsedExam["questions"] : [];
  return {
    title: String(object.title || "مسودة AI"),
    instructions: typeof object.instructions === "string" ? object.instructions : "",
    groundedInNotes: Boolean(object.groundedInNotes),
    questions,
  };
}

export async function ensureGroup(subject = "عام") {
  const page = await academicService.groups(undefined, 50);
  if (page.items[0]) return page.items[0];
  return academicService.createGroup({
    name: "مجموعتي الأولى",
    description: "اتعملت تلقائي عشان الـ AI يشتغل",
    subject,
    monthlyFee: 100,
    academicYear: "2026-2027",
  });
}

export async function generateFromSource(input: {
  groupId?: string;
  subject: string;
  topic: string;
  sourceMaterial: string;
  questionCount?: number;
  totalMarks?: number;
  instructions?: string;
  easyCount?: number;
  mediumCount?: number;
  hardCount?: number;
  questionTypes?: string[];
}): Promise<{ model: string; exam: ParsedExam }> {
  const source = input.sourceMaterial.trim();
  const groupId = input.groupId || (await ensureGroup(input.subject)).id;
  const draft = await learningService.draftAiExam({
    groupId,
    subject: input.subject || "عام",
    topic: input.topic,
    questionCount: input.questionCount ?? 6,
    totalMarks: input.totalMarks ?? 20,
    instructions: input.instructions || undefined,
    sourceMaterial: source ? source.slice(0, 90000) : undefined,
    easyCount: input.easyCount,
    mediumCount: input.mediumCount,
    hardCount: input.hardCount,
    questionTypes: input.questionTypes,
    allowGeneralKnowledge: true,
  });
  return {
    model: draft.model,
    exam: {
      title: draft.title,
      instructions: draft.instructions || "",
      groundedInNotes: draft.groundedInNotes,
      questions: draft.questions.map((q) => ({
        text: q.text,
        marks: q.marks,
        questionType: q.questionType,
        difficulty: q.difficulty,
        options: q.options,
        answerKey: q.answerKey,
      })),
    },
  };
}

export async function askFromSource(input: {
  question: string;
  sourceMaterial?: string;
  subject?: string;
  groupId?: string;
  history?: { role: "user" | "assistant"; content: string }[];
}): Promise<string> {
  const result = await learningService.ask({
    question: input.question.trim(),
    subject: input.subject,
    groupId: input.groupId,
    history: input.history,
  });
  if (!result.answer?.trim()) throw new Error("Volt IQ رجّع رد فاضي.");
  return result.answer.trim();
}

export function combineSources(files: { name: string; text: string }[]) {
  return files.map((file) => `## ${file.name}\n${file.text}`).join("\n\n").trim();
}
