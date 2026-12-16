import { apiRequest, jsonBody, queryString } from "./api-client";
import type {
  Announcement, ApiPage, Assignment, AssignmentSubmission, ClassSession, GroupAnalysis, GroupAttendanceSummary, GroupRecord, StudentRecord,
} from "./api-types";

export const academicService = {
  students(cursor?: string, limit = 50, search?: string) {
    return apiRequest<ApiPage<StudentRecord>>(`/students/${queryString({ cursor, limit, search })}`);
  },
  student(id: string) { return apiRequest<StudentRecord>(`/students/${id}`); },
  createStudent(input: {
    fullName: string; studentCode?: string; guardianName?: string; guardianPhone?: string;
    guardianEmail?: string; dateOfBirth?: string; gender?: string; notes?: string; groupId: string; phone?: string; agreedFee?: number;
  }) { return apiRequest<StudentRecord>("/students/", { method: "POST", body: jsonBody(input) }); },
  updateStudent(id: string, input: {
    fullName?: string; guardianName?: string; guardianPhone?: string; guardianEmail?: string;
    dateOfBirth?: string; status?: string; notes?: string; phone?: string; agreedFee?: number;
  }) { return apiRequest<StudentRecord>(`/students/${id}`, { method: "PUT", body: jsonBody(input) }); },
  archiveStudent(id: string) { return apiRequest<void>(`/students/${id}`, { method: "DELETE" }); },
  async importStudents(file: File) {
    const body = new FormData(); body.append("file", file);
    return apiRequest<{ imported: number; skipped: number; errors: string[] }>("/students/import", { method: "POST", body });
  },
  queueStudentExport() { return apiRequest<{ id: string; status: string }>("/students/export", { method: "POST" }); },
  studentExport(id: string) { return apiRequest<{ id: string; status: string; fileName: string; downloadUrl: string | null; expiresAt: string; error: string | null }>(`/students/exports/${id}`); },
  groups(cursor?: string, limit = 50) {
    return apiRequest<ApiPage<GroupRecord>>(`/groups/${queryString({ cursor, limit })}`);
  },
  group(id: string) { return apiRequest<GroupRecord>(`/groups/${id}`); },
  createGroup(input: {
    name: string; description?: string; subject?: string; monthlyFee: number;
    capacity?: number; academicYear: string; teacherId?: string;
  }) { return apiRequest<GroupRecord>("/groups/", { method: "POST", body: jsonBody(input) }); },
  assignTeacher(groupId: string, teacherId: string | null) {
    return apiRequest<GroupRecord>(`/groups/${groupId}/teacher`, { method: "PUT", body: jsonBody({ teacherId }) });
  },
  updateSchedule(groupId: string, input: { days: string[]; time: string | null }) {
    return apiRequest<GroupRecord>(`/groups/${groupId}/schedule`, { method: "PUT", body: jsonBody(input) });
  },
  groupSessions(groupId: string) { return apiRequest<ClassSession[]>(`/groups/${groupId}/sessions`); },
  createSession(groupId: string, input: { title: string; startsAt: string; endsAt: string; location?: string }) {
    return apiRequest<ClassSession>(`/groups/${groupId}/sessions`, { method: "POST", body: jsonBody(input) });
  },
  enroll(groupId: string, studentId: string) {
    return apiRequest<void>(`/groups/${groupId}/enrollments`, { method: "POST", body: jsonBody({ studentId }) });
  },
  unenroll(groupId: string, studentId: string) {
    return apiRequest<void>(`/groups/${groupId}/enrollments/${studentId}`, { method: "DELETE" });
  },
  groupStudents(groupId: string, cursor?: string, limit = 100) {
    return apiRequest<ApiPage<StudentRecord>>(`/groups/${groupId}/students${queryString({ cursor, limit })}`);
  },
  transferStudent(studentId: string, input: { fromGroupId?: string | null; toGroupId: string }) {
    return apiRequest<StudentRecord>(`/students/${studentId}/transfer`, {
      method: "POST",
      body: jsonBody({ fromGroupId: input.fromGroupId || null, toGroupId: input.toGroupId }),
    });
  },
  reissueStudentInvite(studentId: string) {
    return apiRequest<StudentRecord>(`/students/${studentId}/invite`, { method: "POST" });
  },
  groupAnalysis(groupId: string) { return apiRequest<GroupAnalysis>(`/groups/${groupId}/analysis`); },
  groupAttendanceSummary(groupId: string) { return apiRequest<GroupAttendanceSummary>(`/groups/${groupId}/attendance-summary`); },
  announcements(groupId: string) { return apiRequest<Announcement[]>(`/groups/${groupId}/announcements`); },
  createAnnouncement(groupId: string, input: { title: string; body: string }) {
    return apiRequest<Announcement>(`/groups/${groupId}/announcements`, { method: "POST", body: jsonBody(input) });
  },
  assignments(groupId: string) { return apiRequest<Assignment[]>(`/groups/${groupId}/assignments`); },
  createAssignment(groupId: string, input: { title: string; instructions?: string; dueOn?: string }) {
    return apiRequest<Assignment>(`/groups/${groupId}/assignments`, { method: "POST", body: jsonBody(input) });
  },
  submissions(groupId: string, assignmentId?: string) {
    return apiRequest<AssignmentSubmission[]>(`/groups/${groupId}/assignments/submissions${queryString({ assignmentId })}`);
  },
  submitAssignment(assignmentId: string, input: { fileId?: string; notes?: string }) {
    return apiRequest<AssignmentSubmission>(`/assignments/${assignmentId}/submissions`, { method: "POST", body: jsonBody(input) });
  },
  attendanceForSession(classSessionId: string) {
    return apiRequest<{ id: string; classSessionId: string; studentId: string; studentName: string; status: string; notes: string | null; recordedAt: string; correctedAt: string | null }[]>(`/attendance/class-sessions/${classSessionId}`);
  },
  recordAttendance(classSessionId: string, entries: { studentId: string; status: string; notes?: string }[]) {
    return apiRequest<unknown[]>("/attendance/", { method: "POST", body: jsonBody({ classSessionId, entries }) });
  },
};
