namespace EduCore.Domain.Common;

public enum UserStatus { Pending = 0, Active = 1, Disabled = 2 }
public enum TenantType { PrivateTeacher = 1, EducationCenter = 2 }
public enum TenantStatus { Active = 1, Suspended = 2, Terminated = 3 }
public enum MembershipRole { Owner = 1, Secretary = 2, Teacher = 3, Student = 4 }
public enum MembershipStatus { Invited = 1, Active = 2, Suspended = 3, Removed = 4 }
public enum InvitationStatus { Pending = 1, Accepted = 2, Expired = 3, Revoked = 4 }
public enum PlatformOperatorStatus { Active = 1, Disabled = 2 }
public enum StudentStatus { Active = 1, Inactive = 2, Archived = 3 }
public enum GroupStatus { Active = 1, Archived = 2 }
public enum EnrollmentStatus { Active = 1, Withdrawn = 2, Completed = 3 }
public enum ClassSessionStatus { Scheduled = 1, Completed = 2, Cancelled = 3 }
public enum AttendanceStatus { Present = 1, Absent = 2, Late = 3, Excused = 4 }
public enum ExamStatus { Draft = 1, Approved = 2, Published = 3, Archived = 4 }
public enum ExamSource { Manual = 1, Ai = 2 }
public enum InvoiceStatus { Draft = 1, Issued = 2, PartiallyPaid = 3, Paid = 4, Void = 5 }
public enum PaymentMethod { Cash = 1, Online = 2 }
public enum PaymentSource { Teacher = 1, Provider = 2 }
public enum PaymentStatus { Pending = 1, Completed = 2, Failed = 3, Reversed = 4 }
public enum ReversalType { Refund = 1, Correction = 2, Cancellation = 3 }
public enum ExpenseStatus { Recorded = 1, Approved = 2, Reversed = 3 }
public enum SubscriptionStatus { Active = 1, Grace = 2, PastDue = 3, Suspended = 4, Cancelled = 5 }
public enum SubscriptionInvoiceStatus { Draft = 1, Issued = 2, Paid = 3, Void = 4 }
public enum NotificationChannel { Email = 1, Sms = 2, WhatsApp = 3 }
public enum NotificationStatus { Queued = 1, Sent = 2, Failed = 3, Simulated = 4 }
public enum AiJobStatus { Queued = 1, Running = 2, Completed = 3, Failed = 4, Approved = 5, Rejected = 6, Cancelled = 7 }
public enum FileStatus { Pending = 1, Uploaded = 2, Deleted = 3 }
public enum BackgroundJobStatus { Queued = 1, Running = 2, Succeeded = 3, Failed = 4, DeadLettered = 5, Cancelled = 6 }
public enum OutboxEventStatus { Pending = 1, Published = 2, Failed = 3, DeadLettered = 4 }
public enum RetentionRunStatus { Running = 1, Completed = 2, Failed = 3 }
public enum AuditActorType { User = 1, PlatformOperator = 2, System = 3 }
public enum PaymentAttemptStatus { Created = 1, Pending = 2, Succeeded = 3, Failed = 4, Cancelled = 5, Refunded = 6 }
public enum ReconciliationStatus { Pending = 1, Matched = 2, Mismatched = 3, Resolved = 4 }
public enum IdempotencyStatus { InProgress = 1, Completed = 2 }
public enum VideoStatus { Pending = 1, Ready = 2, Failed = 3, Deleted = 4 }
