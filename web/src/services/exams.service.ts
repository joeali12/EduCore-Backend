import { apiDownload, apiRequest, jsonBody, queryString } from "./api-client";
import type { ApiPage, ExamRecord } from "./api-types";

export const examsService = {
  list(cursor?: string, limit = 50) { return apiRequest<ApiPage<ExamRecord>>(`/exams/${queryString({ cursor, limit })}`); },
  get(id: string) { return apiRequest<ExamRecord>(`/exams/${id}`); },
  create(input: {
    groupId: string; title: string; instructions?: string;
    questions: { text: string; marks: number; answerKey?: string }[];
    generateFromAi?: boolean; aiPrompt?: string;
  }) { return apiRequest<ExamRecord>("/exams/", { method: "POST", body: jsonBody(input) }); },
  approve(id: string) { return apiRequest<ExamRecord>(`/exams/${id}/approve`, { method: "POST" }); },
  grade(id: string, marks: { studentId: string; score: number; notes?: string }[]) {
    return apiRequest<unknown>(`/exams/${id}/grades`, { method: "POST", body: jsonBody({ marks }) });
  },
  printAssignments(id: string) { return apiRequest<unknown>(`/exams/${id}/print-assignments`, { method: "POST" }); },
  downloadDocx(id: string) { return apiDownload(`/exams/${id}/docx`); },
};
