using EduCore.Contracts.Academic;
using EduCore.Contracts.Attendance;
using EduCore.Contracts.Auth;
using EduCore.Contracts.Common;
using EduCore.Contracts.Exams;
using EduCore.Contracts.Finance;
using EduCore.Contracts.Learning;
using EduCore.Contracts.Platform;
using EduCore.Contracts.Reporting;
using EduCore.Contracts.Subscriptions;
using EduCore.Contracts.Tenancy;

namespace EduCore.Application.Abstractions.Services;

/// <summary>
/// Server-side login result. <see cref="SessionToken"/> stays inside the API
/// boundary so it can be written to the HttpOnly cookie and is not part of the
/// public contracts assembly surface.
/// </summary>
public sealed record AuthenticatedSession(
    string SessionToken,
    DateTimeOffset ExpiresAt,
    SessionResponse Session);

/// <summary>
/// Password login outcome. Platform operators may receive <see cref="MfaRequired"/>
/// instead of an immediate <see cref="Session"/>.
/// </summary>
public sealed record LoginResult(
    bool MfaRequired,
    string? MfaToken,
    bool WebAuthnRegistrationRequired,
    AuthenticatedSession? Session);

public interface IAuthService
{
    Task<LoginResult> LoginAsync(LoginRequest request, string? ip, string? userAgent, CancellationToken cancellationToken);
    /// <summary>Returns Fido2 CredentialCreateOptions JSON (base64url) for the browser.</summary>
    Task<string> GetWebAuthnRegisterOptionsAsync(string mfaToken, CancellationToken cancellationToken);
    Task CompleteWebAuthnRegisterAsync(string mfaToken, string attestationJson, CancellationToken cancellationToken);
    /// <summary>Returns Fido2 AssertionOptions JSON (base64url) for the browser.</summary>
    Task<string> GetWebAuthnAssertOptionsAsync(string mfaToken, CancellationToken cancellationToken);
    Task<AuthenticatedSession> CompleteWebAuthnAssertAsync(
        string mfaToken,
        string assertionJson,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken);
    Task<SessionResponse?> ResolveSessionAsync(string sessionToken, CancellationToken cancellationToken);
    Task LogoutAsync(string sessionToken, CancellationToken cancellationToken);
    /// <summary>DEMO 1 hybrid: password login that issues Bearer access + refresh bound to a server session.</summary>
    Task<TokenResponse> IssueApiTokensAsync(TokenLoginRequest request, string? ip, string? userAgent, CancellationToken cancellationToken);
    /// <summary>Local Development only: create a workspace + owner and issue API tokens.</summary>
    Task<TokenResponse> WelcomeSignupAsync(WelcomeSignupRequest request, string? ip, string? userAgent, CancellationToken cancellationToken);
    Task<TokenResponse> RefreshApiTokensAsync(string refreshToken, CancellationToken cancellationToken);
    Task<SessionResponse?> ResolveBearerAsync(string accessToken, CancellationToken cancellationToken);
    Task LogoutBearerAsync(string accessToken, CancellationToken cancellationToken);
    Task<AuthenticatedSession> SwitchTenantAsync(string sessionToken, Guid tenantId, CancellationToken cancellationToken);
    Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken);
    Task ResetPasswordAsync(string token, string newPassword, CancellationToken cancellationToken);
    Task AcceptInvitationAsync(string token, string fullName, string password, CancellationToken cancellationToken);
    Task<TokenResponse> ActivateStudentAsync(ActivateStudentRequest request, string? ip, string? userAgent, CancellationToken cancellationToken);
    Task<TokenResponse> IssueStudentApiTokensAsync(StudentTokenLoginRequest request, string? ip, string? userAgent, CancellationToken cancellationToken);
    /// <summary>
    /// Platform-operator disablement: marks the account Disabled and revokes
    /// every active session in the same transaction (ADR-005-M).
    /// </summary>
    Task<DisableAccountResponse> DisableAccountAsync(Guid userId, Guid actorUserId, CancellationToken cancellationToken);
    Task<InvitationResponse> CreateInvitationAsync(Guid tenantId, CreateInvitationRequest request, Guid actorUserId, bool exposeDevelopmentToken, CancellationToken cancellationToken);
    Task<IReadOnlyList<MembershipResponse>> ListMembershipsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<MembershipResponse> UpdateMembershipAsync(Guid tenantId, Guid membershipId, UpdateMembershipRequest request, Guid actorUserId, CancellationToken cancellationToken);
}

public interface ITenantProvisioningService
{
    Task<ProvisionTenantResponse> ProvisionAsync(CreateTenantRequest request, Guid platformUserId, bool exposeDevelopmentToken, CancellationToken cancellationToken);
    Task<IReadOnlyList<TenantResponse>> ListAsync(CancellationToken cancellationToken);
    Task<TenantResponse?> GetAsync(Guid tenantId, CancellationToken cancellationToken);
}

public interface IStudentService
{
    Task<PagedResult<StudentResponse>> ListAsync(string? cursor, int limit, string? search, CancellationToken cancellationToken);
    Task<StudentResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<StudentResponse> CreateAsync(CreateStudentRequest request, CancellationToken cancellationToken);
    Task<StudentResponse> UpdateAsync(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken);
    Task<StudentResponse> ReissueInviteAsync(Guid id, CancellationToken cancellationToken);
    Task ArchiveAsync(Guid id, CancellationToken cancellationToken);
    Task<ImportResult> ImportAsync(Stream stream, CancellationToken cancellationToken);
    Task<byte[]> ExportAsync(CancellationToken cancellationToken);
    Task<ExportJobResponse> QueueExportAsync(CancellationToken cancellationToken);
    Task<byte[]> BuildExportAsync(CancellationToken cancellationToken);
}

public interface IGroupService
{
    Task<PagedResult<GroupResponse>> ListAsync(string? cursor, int limit, CancellationToken cancellationToken);
    Task<GroupResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<GroupResponse> CreateAsync(CreateGroupRequest request, CancellationToken cancellationToken);
    Task<GroupResponse> AssignTeacherAsync(Guid groupId, Guid? teacherId, CancellationToken cancellationToken);
    Task<GroupResponse> UpdateScheduleAsync(Guid groupId, UpdateGroupScheduleRequest request, CancellationToken cancellationToken);
    Task<PagedResult<StudentResponse>> ListStudentsAsync(Guid groupId, string? cursor, int limit, CancellationToken cancellationToken);
    Task<ClassSessionResponse> CreateSessionAsync(Guid groupId, CreateClassSessionRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<ClassSessionResponse>> ListSessionsAsync(Guid groupId, CancellationToken cancellationToken);
    Task EnrollAsync(Guid groupId, Guid studentId, CancellationToken cancellationToken);
    Task<StudentResponse> TransferStudentAsync(Guid studentId, TransferStudentRequest request, CancellationToken cancellationToken);
    Task UnenrollAsync(Guid groupId, Guid studentId, CancellationToken cancellationToken);
    Task<GroupAnalysisResponse> GetAnalysisAsync(Guid groupId, CancellationToken cancellationToken);
    Task<GroupAttendanceSummaryResponse> GetAttendanceSummaryAsync(Guid groupId, CancellationToken cancellationToken);
}

public interface IGroupClassroomService
{
    Task<IReadOnlyList<GroupAnnouncementResponse>> ListAnnouncementsAsync(Guid groupId, CancellationToken cancellationToken);
    Task<GroupAnnouncementResponse> CreateAnnouncementAsync(Guid groupId, CreateGroupAnnouncementRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<GroupAssignmentResponse>> ListAssignmentsAsync(Guid groupId, CancellationToken cancellationToken);
    Task<GroupAssignmentResponse> CreateAssignmentAsync(Guid groupId, CreateGroupAssignmentRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<GroupAssignmentSubmissionResponse>> ListSubmissionsAsync(Guid groupId, Guid? assignmentId, CancellationToken cancellationToken);
    Task<GroupAssignmentSubmissionResponse> SubmitAssignmentAsync(Guid assignmentId, SubmitGroupAssignmentRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<GroupOperationalSignalResponse>> ListSignalsAsync(Guid? groupId, bool unresolvedOnly, CancellationToken cancellationToken);
    Task<GroupOperationalSignalResponse> CreateSignalAsync(Guid groupId, CreateGroupOperationalSignalRequest request, CancellationToken cancellationToken);
    Task<GroupOperationalSignalResponse> ResolveSignalAsync(Guid signalId, CancellationToken cancellationToken);
}

public interface IAttendanceService
{
    Task<IReadOnlyList<AttendanceResponse>> UpsertAsync(UpsertAttendanceRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<AttendanceResponse>> ListBySessionAsync(Guid classSessionId, CancellationToken cancellationToken);
}

public interface IExamService
{
    Task<ExamResponse> CreateAsync(CreateExamRequest request, CancellationToken cancellationToken);
    Task<ExamResponse> UpdateAsync(Guid id, UpdateExamRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamResponse> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<ExamResponse>> ListAsync(string? cursor, int limit, CancellationToken cancellationToken);
    Task<ExamResponse> ApproveAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<ExamMarkResponse>> GradeAsync(Guid id, GradeExamRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<ExamMarkResponse>> ListMarksAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamSubmissionResponse> SubmitAsync(Guid id, SubmitExamRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<ExamSubmissionResponse>> ListSubmissionsAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamPrintResponse> CreatePrintAssignmentsAsync(Guid id, CancellationToken cancellationToken);
    Task<PrintableExamResponse> ResolvePrintAsync(string token, CancellationToken cancellationToken);
    Task<byte[]> ExportDocxAsync(Guid id, CancellationToken cancellationToken);
}

public interface IF6CollectService
{
    Task<F6CollectResponse> CollectAsync(F6CollectRequest request, string idempotencyKey, CancellationToken cancellationToken);
}

public interface IFinanceService
{
    Task<PagedResult<InvoiceResponse>> ListInvoicesAsync(string? cursor, int limit, string? status, CancellationToken cancellationToken);
    Task<InvoiceResponse> GetInvoiceAsync(Guid id, CancellationToken cancellationToken);
    Task<InvoiceResponse> CreateInvoiceAsync(CreateInvoiceRequest request, CancellationToken cancellationToken);
    Task<InvoiceResponse> VoidInvoiceAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<PaymentResponse>> ListPaymentsAsync(string? cursor, int limit, CancellationToken cancellationToken);
    Task<PaymentResponse> CreatePaymentAsync(CreatePaymentRequest request, string idempotencyKey, CancellationToken cancellationToken);
    Task<PaymentResponse> ReversePaymentAsync(Guid paymentId, ReversePaymentRequest request, string idempotencyKey, CancellationToken cancellationToken);
    Task<WebhookProcessingResponse> ProcessWebhookAsync(string provider, string rawBody, string? signature, CancellationToken cancellationToken);
    Task<WebhookProcessingResponse> ReconcilePaymentAttemptAsync(Guid attemptId, CancellationToken cancellationToken);
    Task<bool> RepairInvoicePaidAmountAsync(Guid invoiceId, CancellationToken cancellationToken);
    Task<ReceiptResponse> CreateReceiptAsync(Guid paymentId, CancellationToken cancellationToken);
    Task<ExpenseResponse> CreateExpenseAsync(CreateExpenseRequest request, CancellationToken cancellationToken);
    Task<PagedResult<ExpenseResponse>> ListExpensesAsync(string? cursor, int limit, CancellationToken cancellationToken);
    Task<ReconciliationResponse> RecordReconciliationAsync(ReconciliationRequest request, CancellationToken cancellationToken);
}

public interface ISubscriptionService
{
    Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken cancellationToken);
    Task<SubscriptionResponse?> GetAsync(CancellationToken cancellationToken);
    Task<SubscriptionResponse> ChangeForTenantAsync(Guid tenantId, ChangeSubscriptionRequest request, Guid actorUserId, CancellationToken cancellationToken);
    Task EnsureNewPaidOperationAllowedAsync(CancellationToken cancellationToken);
    Task EnsureStudentCapacityAsync(int additionalStudents, CancellationToken cancellationToken);
    Task EnsureStaffCapacityAsync(CancellationToken cancellationToken);
    Task<SubscriptionResponse> EvaluateCurrentTenantAsync(CancellationToken cancellationToken);
}

public interface IReportingService
{
    Task<DashboardResponse> GetDashboardAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<MonthlyFinanceRow>> GetMonthlyFinanceAsync(int months, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentReportRow>> GetPaymentReportAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
    Task<ExportTicketResponse> ExportPaymentsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
    Task<ExportJobResponse> QueuePaymentExportAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
    Task<ExportJobResponse> GetExportAsync(Guid id, CancellationToken cancellationToken, string? expectedJobType = null);
    Task<byte[]> BuildPaymentExportAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}

public interface IAiService
{
    Task<AiJobResponse> QueueExamAsync(CreateAiExamRequest request, CancellationToken cancellationToken);
    Task<DraftAiExamResponse> DraftExamAsync(CreateAiExamRequest request, CancellationToken cancellationToken);
    Task<AiJobResponse> GetJobAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<AiJobResponse>> ListJobsAsync(string? cursor, int limit, CancellationToken cancellationToken);
    Task<AiJobResponse> ReviewAsync(Guid id, ReviewAiJobRequest request, CancellationToken cancellationToken);
    Task<AskAiResponse> AskAsync(AskAiRequest request, CancellationToken cancellationToken);
    IAsyncEnumerable<string> AskStreamAsync(AskAiRequest request, CancellationToken cancellationToken);
    Task<AiStatusResponse> GetStatusAsync(CancellationToken cancellationToken);
}

public interface IFileService
{
    Task<FileUploadTicketResponse> CreateUploadAsync(CreateFileUploadRequest request, CancellationToken cancellationToken);
    Task<FileObjectResponse> CompleteUploadAsync(Guid fileId, CancellationToken cancellationToken);
    Task<FileObjectResponse> AcceptDirectUploadAsync(Guid fileId, Stream content, string? contentType, CancellationToken cancellationToken);
    Task AttachExtractedTextAsync(Guid fileId, string text, CancellationToken cancellationToken);
    Task<FileDownloadTicketResponse> CreateDownloadAsync(Guid fileId, CancellationToken cancellationToken);
    Task<IReadOnlyList<FileObjectResponse>> ListAsync(Guid? groupId, CancellationToken cancellationToken);
}

public sealed record FileObjectResponse(Guid Id, string FileName, string ContentType, long SizeBytes, string Status);

public interface INotificationService
{
    Task<Guid> QueueAsync(QueueNotificationRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<CommunicationPreferenceResponse>> ListPreferencesAsync(Guid studentId, CancellationToken cancellationToken);
    Task<CommunicationPreferenceResponse> SetPreferenceAsync(Guid studentId, SetCommunicationPreferenceRequest request, CancellationToken cancellationToken);
}

public interface IRetentionService
{
    Task<IReadOnlyList<RetentionPolicyResponse>> ListPoliciesAsync(CancellationToken cancellationToken);
    Task<RetentionPolicyResponse> CreatePolicyAsync(CreateRetentionPolicyRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<LegalHoldResponse>> ListLegalHoldsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<LegalHoldResponse> CreateLegalHoldAsync(CreateLegalHoldRequest request, CancellationToken cancellationToken);
    Task<LegalHoldResponse> ReleaseLegalHoldAsync(Guid holdId, CancellationToken cancellationToken);
    Task<RetentionRunResponse> RunAsync(RetentionRunRequest request, CancellationToken cancellationToken);
}

public interface IPlatformService
{
    Task<IReadOnlyList<AuditLogResponse>> ListAuditLogsAsync(int limit, CancellationToken cancellationToken);
}
