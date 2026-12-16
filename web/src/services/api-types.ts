export type ApiPage<T> = { items: T[]; nextCursor: string | null };
export type ApiErrorBody = { code: string; message: string; traceId?: string; details?: Record<string, string[]> };

export type TenantChoice = { id: string; name: string; role: string };
export type Session = {
  userId: string;
  email: string;
  fullName: string;
  activeTenantId: string | null;
  activeTenantName: string | null;
  role: string;
  permissions: string[];
  availableTenants: TenantChoice[];
  isPlatformOperator: boolean;
  realUserId?: string | null;
  actingAsUserId?: string | null;
  actingAsFullName?: string | null;
};
export type LoginResult = { session: Session; expiresAt: string };

export type StudentRecord = {
  id: string; studentCode: string; fullName: string; guardianName: string | null;
  guardianPhone: string | null; guardianEmail: string | null; dateOfBirth: string | null;
  status: string; enrolledAt: string; updatedAt: string;
  groupId?: string | null; groupName?: string | null; activationUrl?: string | null; portalActive?: boolean;
  phone?: string | null; qrPayload?: string | null; agreedFee?: number | null;
};
export type GroupAnalysis = {
  groupId: string; name: string; subject: string | null; activeStudents: number;
  examsCount: number; assignmentsCount: number; announcementsCount: number;
  pendingSubmissions: number; outstandingTotal: number; monthlyFee: number;
};
export type StudentAttendanceSummaryItem = {
  studentId: string; presentCount: number; absentCount: number; lateCount: number; excusedCount: number; lastStatus: string | null;
};
export type GroupAttendanceSummary = {
  groupId: string; totalSessions: number; presentTotal: number; absentTotal: number; lateTotal: number;
  students: StudentAttendanceSummaryItem[];
};
export type Announcement = { id: string; groupId: string; title: string; body: string; publishedAt: string };
export type Assignment = {
  id: string; groupId: string; title: string; instructions: string | null;
  dueOn: string | null; attachmentFileId: string | null; linkedExamId: string | null; createdAt: string;
};
export type AssignmentSubmission = {
  id: string; assignmentId: string; studentId: string; studentName: string;
  fileId: string | null; notes: string | null; submittedAt: string;
};
export type FileObject = { id: string; fileName: string; contentType: string; sizeBytes: number; status: string };
export type GroupRecord = {
  id: string; name: string; description: string | null; subject: string | null;
  monthlyFee: number; capacity: number | null; status: string; academicYear: string;
  activeEnrollments: number; teacherId?: string | null;
  scheduleDays?: string[]; scheduleTime?: string | null;
};
export type ClassSession = {
  id: string; groupId: string; title: string; startsAt: string; endsAt: string;
  location: string | null; status: string;
};
export type ExamQuestion = {
  id: string; sortOrder: number; text: string; marks: number;
  questionType?: string; difficulty?: string; options?: string[]; answerKey?: string | null;
};
export type ExamRecord = {
  id: string; groupId: string; title: string; instructions: string | null; totalMarks: number;
  status: string; source: string; aiJobId: string | null; approvedAt: string | null; questions: ExamQuestion[];
};
export type DraftExamQuestion = {
  text: string; marks: number; questionType: string; difficulty: string; options: string[]; answerKey?: string | null;
};
export type DraftAiExamResult = {
  title: string; instructions: string | null; groundedInNotes: boolean; model: string; questions: DraftExamQuestion[];
};
export type ExamSubmittedAnswer = {
  questionId: string; questionText: string; questionType: string; marks: number;
  answer: string | null; correctAnswer: string | null; isCorrect: boolean | null;
};
export type ExamSubmission = {
  id: string; examId: string; studentId: string; studentName: string; studentCode: string;
  autoScore: number | null; finalScore: number | null; status: string; submittedAt: string;
  answers: ExamSubmittedAnswer[];
};
export type ExamMark = { studentId: string; studentName: string; score: number; notes: string | null };
export type AiJob = {
  id: string; jobType: string; status: string; outputJson: string | null; model: string | null;
  promptTokens: number; completionTokens: number; costUsd: number; error: string | null;
  createdAt: string; reviewedAt: string | null;
};
export type Invoice = {
  id: string; number: string; studentId: string | null; studentName: string | null;
  issueDate: string; dueDate: string; currency: string; subtotal: number; totalAmount: number;
  paidAmount: number; balance: number; status: string; isOverdue: boolean;
  lines: { id: string; description: string; quantity: number; unitAmount: number; lineAmount: number }[];
};
export type Payment = {
  id: string; number: string; studentId: string; studentName: string; amount: number;
  currency: string; method: string; source: string; status: string; paidAt: string | null;
  allocations: { invoiceId: string; invoiceNumber: string; amount: number }[];
  checkoutUrl: string | null; checkoutExpiresAt: string | null;
};
export type Expense = {
  id: string; category: string; vendor: string | null; expenseDate: string;
  amount: number; currency: string; status: string; notes: string | null;
};
export type DashboardReport = {
  activeStudents: number; activeGroups: number; sessionsToday: number; attendancePresentToday: number;
  collectedThisMonth: number; outstandingTotal: number; overdueInvoices: number; aiJobsThisMonth: number;
};
export type MonthlyFinanceRow = {
  month: string; invoiced: number; collected: number; outstanding: number; grossCollected: number; reversals: number;
};
export type PaymentReportRow = {
  paymentNumber: string; studentName: string; amount: number; method: string; status: string;
  paidAt: string | null; grossAmount: number; reversedAmount: number;
};
export type ExportJob = {
  id: string; status: string; fileName: string; downloadUrl: string | null; expiresAt: string; error: string | null;
};
export type FileUploadTicket = { fileId: string; uploadUrl: string; expiresAt: string; objectKey: string };
export type FileDownloadTicket = { downloadUrl: string; expiresAt: string };
export type Membership = {
  id: string; userId: string; email: string; fullName: string; role: string; status: string;
  permissionsVersion: number; permissions: string[]; acceptedAt: string | null;
};
