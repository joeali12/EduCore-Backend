import { academicService, learningService } from "../services";
import type { AiJob } from "../services/api-types";

export type ParsedExam = {
  title: string;
  instructions: string;
  questions: { text: string; marks?: number; answerKey?: string; options?: string[] }[];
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
  subject: string;
  topic: string;
  sourceMaterial: string;
  questionCount?: number;
  totalMarks?: number;
  instructions?: string;
}): Promise<{ job: AiJob; exam: ParsedExam }> {
  const source = input.sourceMaterial.trim();
  const group = await ensureGroup(input.subject);
  const job = await learningService.createAiExam({
    groupId: group.id,
    subject: input.subject || group.subject || "عام",
    topic: input.topic,
    questionCount: input.questionCount ?? 4,
    totalMarks: input.totalMarks ?? 20,
    instructions: input.instructions || "exam",
    sourceMaterial: source.slice(0, 90000),
  });
  const done = await learningService.pollJob(job.id, 24, 2500);
  if (done.status !== "Completed") throw new Error(done.error || `التوليد: ${done.status || "فشل"}`);
  return { job: done, exam: parseJobOutput(done.outputJson) };
}

export async function askFromSource(input: {
  question: string;
  sourceMaterial?: string;
  subject?: string;
  history?: { role: "user" | "assistant"; content: string }[];
}): Promise<string> {
  const result = await learningService.ask({
    question: input.question.trim(),
    subject: input.subject,
    history: input.history,
  });
  if (!result.answer?.trim()) throw new Error("الـ AI رجّع رد فاضي.");
  return result.answer.trim();
}

export function combineSources(files: { name: string; text: string }[]) {
  return files.map((file) => `## ${file.name}\n${file.text}`).join("\n\n").trim();
}
