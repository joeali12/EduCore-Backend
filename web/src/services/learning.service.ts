import { extractFileQuiet } from "../lib/extract-file";
import { apiRequest, jsonBody, queryString } from "./api-client";
import type { AiJob, FileDownloadTicket, FileObject, FileUploadTicket } from "./api-types";

export const learningService = {
  aiJobs(cursor?: string, limit = 50) { return apiRequest<{ items: AiJob[]; nextCursor: string | null }>(`/ai/jobs${queryString({ cursor, limit })}`); },
  aiJob(id: string) { return apiRequest<AiJob>(`/ai/jobs/${id}`); },
  ask(input: { question: string; sourceMaterial?: string; subject?: string; history?: { role: string; content: string }[] }) {
    return apiRequest<{ answer: string; model: string }>("/ai/ask", { method: "POST", body: jsonBody(input) });
  },
  createAiExam(input: {
    groupId: string; subject: string; topic: string; questionCount: number; totalMarks: number;
    instructions?: string; sourceMaterial?: string;
  }) {
    return apiRequest<AiJob>("/ai/exams", { method: "POST", body: jsonBody(input) });
  },
  async pollJob(id: string, attempts = 40, delayMs = 3000) {
    let job = await this.aiJob(id);
    for (let i = 0; i < attempts && (job.status === "Queued" || job.status === "Running"); i += 1) {
      await new Promise((resolve) => setTimeout(resolve, delayMs));
      job = await this.aiJob(id);
    }
    return job;
  },
  reviewAiJob(id: string, input: { approve: boolean; notes?: string }) {
    return apiRequest<unknown>(`/ai/jobs/${id}/review`, { method: "POST", body: jsonBody(input) });
  },
  createUpload(input: { fileName: string; contentType: string; sizeBytes: number; groupId?: string; isVideo: boolean }) {
    return apiRequest<FileUploadTicket>("/files/uploads", { method: "POST", body: jsonBody(input) });
  },
  guessContentType(file: File) {
    const type = (file.type || "").trim().toLowerCase();
    if (type && type !== "application/octet-stream") return type;
    const name = file.name.toLowerCase();
    if (name.endsWith(".pdf")) return "application/pdf";
    if (name.endsWith(".docx")) return "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    if (name.endsWith(".txt")) return "text/plain";
    if (name.endsWith(".md")) return "text/markdown";
    if (name.endsWith(".csv")) return "text/csv";
    return "application/octet-stream";
  },
  async uploadFile(file: File, groupId?: string, isVideo = false) {
    const contentType = this.guessContentType(file);
    const ticket = await this.createUpload({
      fileName: file.name,
      contentType,
      sizeBytes: Math.max(file.size, 1),
      groupId,
      isVideo: isVideo || contentType.startsWith("video/"),
    });
    await apiRequest<unknown>(`/files/${ticket.fileId}/content`, {
      method: "PUT",
      body: file,
      headers: { "Content-Type": contentType },
    });
    const text = await extractFileQuiet(file);
    if (text) {
      await this.attachText(ticket.fileId, text).catch(() => undefined);
    }
    return ticket;
  },
  attachText(fileId: string, text: string) {
    return apiRequest<unknown>(`/files/${fileId}/text`, { method: "POST", body: jsonBody({ text: text.slice(0, 100000) }) });
  },
  completeUpload(fileId: string) { return apiRequest<unknown>(`/files/${fileId}/complete`, { method: "POST" }); },
  listFiles(groupId?: string) { return apiRequest<FileObject[]>(`/files${queryString({ groupId })}`); },
  downloadTicket(fileId: string) { return apiRequest<FileDownloadTicket>(`/files/${fileId}/download`); },
  notify(input: { channel: string; recipient: string; template: string; subject: string; body: string; studentId?: string }) {
    return apiRequest<{ id: string }>("/notifications", { method: "POST", body: jsonBody(input) });
  },
  communicationPreferences(studentId: string) {
    return apiRequest<{ studentId: string; channel: string; optIn: boolean; updatedAt: string }[]>(`/students/${studentId}/communication-preferences/`);
  },
  setCommunicationPreference(studentId: string, input: { channel: string; optIn: boolean }) {
    return apiRequest<unknown>(`/students/${studentId}/communication-preferences/`, { method: "PUT", body: jsonBody(input) });
  },
};
