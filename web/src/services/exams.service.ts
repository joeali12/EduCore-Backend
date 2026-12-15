import { apiDownload, apiRequest, jsonBody, queryString } from "./api-client";
import type { ApiPage, ExamMark, ExamRecord, ExamSubmission } from "./api-types";

export const examsService = {
  list(cursor?: string, limit = 50) { return apiRequest<ApiPage<ExamRecord>>(`/exams/${queryString({ cursor, limit })}`); },
  get(id: string) { return apiRequest<ExamRecord>(`/exams/${id}`); },
  create(input: {
    groupId: string; title: string; instructions?: string;
    questions: {
      text: string; marks: number; answerKey?: string;
      questionType?: string; difficulty?: string; options?: string[];
    }[];
    generateFromAi?: boolean; aiPrompt?: string;
  }) { return apiRequest<ExamRecord>("/exams/", { method: "POST", body: jsonBody(input) }); },
  update(id: string, input: {
    title: string; instructions?: string;
    questions: {
      text: string; marks: number; answerKey?: string;
      questionType?: string; difficulty?: string; options?: string[];
    }[];
    publish?: boolean;
  }) { return apiRequest<ExamRecord>(`/exams/${id}`, { method: "PUT", body: jsonBody(input) }); },
  delete(id: string) { return apiRequest<void>(`/exams/${id}`, { method: "DELETE" }); },
  approve(id: string) { return apiRequest<ExamRecord>(`/exams/${id}/approve`, { method: "POST" }); },
  grade(id: string, marks: { studentId: string; score: number; notes?: string }[]) {
    return apiRequest<ExamMark[]>(`/exams/${id}/grades`, { method: "POST", body: jsonBody({ marks }) });
  },
  marks(id: string) { return apiRequest<ExamMark[]>(`/exams/${id}/marks`); },
  submit(id: string, answers: { questionId: string; answer: string }[]) {
    return apiRequest<ExamSubmission>(`/exams/${id}/submit`, { method: "POST", body: jsonBody({ answers }) });
  },
  submissions(id: string) { return apiRequest<ExamSubmission[]>(`/exams/${id}/submissions`); },
  printAssignments(id: string) { return apiRequest<unknown>(`/exams/${id}/print-assignments`, { method: "POST" }); },
  downloadDocx(id: string) { return apiDownload(`/exams/${id}/docx`); },
};
