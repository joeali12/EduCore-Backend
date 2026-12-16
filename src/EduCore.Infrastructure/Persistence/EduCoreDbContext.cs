using System.Text;
using EduCore.Application.Abstractions;
using EduCore.Domain.Academic;
using EduCore.Domain.Attendance;
using EduCore.Domain.Common;
using EduCore.Domain.Exams;
using EduCore.Domain.Finance;
using EduCore.Domain.Identity;
using EduCore.Domain.Learning;
using EduCore.Domain.Notifications;
using EduCore.Domain.Platform;
using EduCore.Domain.Subscriptions;
using EduCore.Domain.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EduCore.Infrastructure.Persistence;

public sealed class EduCoreDbContext(
    DbContextOptions<EduCoreDbContext> options,
    ITenantContextAccessor tenantContext,
    IClock clock) : DbContext(options)
{
    private Guid? CurrentTenant => tenantContext.TenantId;
    private bool IsPlatform => tenantContext.IsPlatformOperator;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantSequence> TenantSequences => Set<TenantSequence>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<EmailVerificationToken> EmailVerificationTokens => Set<EmailVerificationToken>();
    public DbSet<PlatformOperator> PlatformOperators => Set<PlatformOperator>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<WebAuthnCredential> WebAuthnCredentials => Set<WebAuthnCredential>();
    public DbSet<WebAuthnChallenge> WebAuthnChallenges => Set<WebAuthnChallenge>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AccessTokenDenial> AccessTokenDenials => Set<AccessTokenDenial>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<ClassSession> ClassSessions => Set<ClassSession>();
    public DbSet<GroupAnnouncement> GroupAnnouncements => Set<GroupAnnouncement>();
    public DbSet<GroupAssignment> GroupAssignments => Set<GroupAssignment>();
    public DbSet<GroupAssignmentSubmission> GroupAssignmentSubmissions => Set<GroupAssignmentSubmission>();
    public DbSet<GroupOperationalSignal> GroupOperationalSignals => Set<GroupOperationalSignal>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamMark> ExamMarks => Set<ExamMark>();
    public DbSet<ExamSubmission> ExamSubmissions => Set<ExamSubmission>();
    public DbSet<ExamPrintAssignment> ExamPrintAssignments => Set<ExamPrintAssignment>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<Reversal> Reversals => Set<Reversal>();
    public DbSet<ReversalAllocation> ReversalAllocations => Set<ReversalAllocation>();
    public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();
    public DbSet<ReconciliationRecord> ReconciliationRecords => Set<ReconciliationRecord>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();
    public DbSet<SubscriptionInvoice> SubscriptionInvoices => Set<SubscriptionInvoice>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<CommunicationPreference> CommunicationPreferences => Set<CommunicationPreference>();
    public DbSet<AiJob> AiJobs => Set<AiJob>();
    public DbSet<FileObject> FileObjects => Set<FileObject>();
    public DbSet<VideoAsset> VideoAssets => Set<VideoAsset>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();
    public DbSet<BackgroundJob> BackgroundJobs => Set<BackgroundJob>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<RetentionPolicy> RetentionPolicies => Set<RetentionPolicy>();
    public DbSet<LegalHold> LegalHolds => Set<LegalHold>();
    public DbSet<RetentionRun> RetentionRuns => Set<RetentionRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureIdentity(modelBuilder);
        ConfigureTenancy(modelBuilder);
        ConfigureAcademic(modelBuilder);
        ConfigureAttendance(modelBuilder);
        ConfigureExams(modelBuilder);
        ConfigureFinance(modelBuilder);
        ConfigureSubscriptions(modelBuilder);
        ConfigureNotifications(modelBuilder);
        ConfigureLearning(modelBuilder);
        ConfigurePlatform(modelBuilder);

        ApplyQueryFilters(modelBuilder);
        ApplySnakeCaseNames(modelBuilder);

        base.OnModelCreating(modelBuilder);
    }

    private static void ConfigureIdentity(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.ToTable("users", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Email).HasMaxLength(320).IsRequired();
            e.Property(x => x.NormalizedEmail).HasMaxLength(320).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.PasswordHash).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
        });

        b.Entity<Session>(e =>
        {
            e.ToTable("sessions", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.IpHash).HasMaxLength(64);
            e.Property(x => x.UserAgentHash).HasMaxLength(64);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.ActiveTenantId);
            e.HasIndex(x => x.ExpiresAt);
        });

        b.Entity<PasswordResetToken>(e =>
        {
            e.ToTable("password_reset_tokens", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
        });

        b.Entity<EmailVerificationToken>(e =>
        {
            e.ToTable("email_verification_tokens", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
        });

        b.Entity<PlatformOperator>(e =>
        {
            e.ToTable("platform_operators", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => x.UserId).IsUnique();
        });

        b.Entity<WebAuthnCredential>(e =>
        {
            e.ToTable("webauthn_credentials", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.CredentialId).IsRequired();
            e.Property(x => x.PublicKey).IsRequired();
            e.Property(x => x.Transports).HasMaxLength(200);
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.CredentialId).IsUnique();
        });

        b.Entity<WebAuthnChallenge>(e =>
        {
            e.ToTable("webauthn_challenges", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Purpose).HasMaxLength(32).IsRequired();
            e.Property(x => x.PendingTokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.OptionsJson).IsRequired();
            e.Property(x => x.IpHash).HasMaxLength(64);
            e.Property(x => x.UserAgentHash).HasMaxLength(64);
            e.HasIndex(x => x.PendingTokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.ExpiresAt);
        });

        b.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_tokens", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.AccessJti).HasMaxLength(64);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.SessionId);
            e.HasIndex(x => x.ExpiresAt);
        });

        b.Entity<AccessTokenDenial>(e =>
        {
            e.ToTable("access_token_denials", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Jti).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.Jti).IsUnique();
            e.HasIndex(x => x.ExpiresAt);
            e.HasIndex(x => x.UserId);
        });

        b.Entity<Membership>(e =>
        {
            e.ToTable("memberships", "tenancy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Permissions).HasColumnType("jsonb");
            e.HasAlternateKey(x => new { x.TenantId, x.UserId });
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Invitation>(e =>
        {
            e.ToTable("invitations", "tenancy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Email).HasMaxLength(320).IsRequired();
            e.Property(x => x.NormalizedEmail).HasMaxLength(320).IsRequired();
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Permissions).HasColumnType("jsonb");
            e.HasIndex(x => x.TokenHash).IsUnique();
            // One pending invitation per normalized address per tenant. Accepted,
            // expired, and revoked rows remain as an audit trail and may coexist.
            e.HasIndex(x => new { x.TenantId, x.NormalizedEmail })
                .IsUnique()
                .HasFilter("\"status\" = 'Pending'");
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureTenancy(ModelBuilder b)
    {
        b.Entity<Tenant>(e =>
        {
            e.ToTable("tenants", "tenancy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(80).IsRequired();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.TimeZoneId).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Slug).IsUnique();
        });

        b.Entity<TenantSequence>(e =>
        {
            e.ToTable("tenant_sequences", "tenancy");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(60).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureAcademic(ModelBuilder b)
    {
        b.Entity<Student>(e =>
        {
            e.ToTable("students", "academic");
            e.HasKey(x => x.Id);
            e.Property(x => x.StudentCode).HasMaxLength(80).IsRequired();
            e.Property(x => x.ActivationTokenHash).HasMaxLength(128);
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.GuardianName).HasMaxLength(200);
            e.Property(x => x.GuardianPhone).HasMaxLength(40);
            e.Property(x => x.Phone).HasMaxLength(40);
            e.Property(x => x.AgreedFee).HasPrecision(18, 2);
            e.Property(x => x.QrPayload).HasMaxLength(160);
            e.Property(x => x.GuardianEmail).HasMaxLength(320);
            e.Property(x => x.Gender).HasMaxLength(30);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => new { x.TenantId, x.StudentCode }).IsUnique();
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.Status, x.FullName });
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Group>(e =>
        {
            e.ToTable("groups", "academic");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Subject).HasMaxLength(120);
            e.Property(x => x.MonthlyFee).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.AcademicYear).HasMaxLength(40).IsRequired();
            e.Property(x => x.ScheduleDays).HasColumnType("text[]").HasDefaultValueSql("ARRAY[]::text[]").IsRequired();
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.Status, x.Name });
            e.HasIndex(x => new { x.TenantId, x.TeacherId, x.Status });
            e.HasOne<Membership>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.TeacherId })
                .HasPrincipalKey(x => new { x.TenantId, x.UserId })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Enrollment>(e =>
        {
            e.ToTable("enrollments", "academic");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => new { x.TenantId, x.StudentId, x.GroupId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.GroupId, x.Status });
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Group>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ClassSession>(e =>
        {
            e.ToTable("class_sessions", "academic");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Location).HasMaxLength(200);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.GroupId, x.StartsAt });
            e.HasOne<Group>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<GroupAnnouncement>(e =>
        {
            e.ToTable("group_announcements", "academic");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Body).HasMaxLength(8000).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.GroupId, x.PublishedAt });
            e.HasOne<Group>().WithMany().HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<GroupAssignment>(e =>
        {
            e.ToTable("group_assignments", "academic");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Instructions).HasMaxLength(4000);
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.GroupId, x.DueOn });
            e.HasOne<Group>().WithMany().HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<FileObject>().WithMany().HasForeignKey(x => new { x.TenantId, x.AttachmentFileId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Exam>().WithMany().HasForeignKey(x => new { x.TenantId, x.LinkedExamId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<GroupAssignmentSubmission>(e =>
        {
            e.ToTable("assignment_submissions", "academic");
            e.HasKey(x => x.Id);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.AssignmentId, x.StudentId }).IsUnique();
            e.HasOne<GroupAssignment>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.AssignmentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<GroupOperationalSignal>(e =>
        {
            e.ToTable("group_operational_signals", "academic");
            e.HasKey(x => x.Id);
            e.Property(x => x.SignalType).HasMaxLength(40).IsRequired();
            e.Property(x => x.Severity).HasMaxLength(20).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Detail).HasMaxLength(4000);
            e.Property(x => x.SuggestedMessage).HasMaxLength(4000);
            e.HasIndex(x => new { x.TenantId, x.GroupId, x.CreatedAt });
            e.HasIndex(x => new { x.TenantId, x.StudentId, x.ResolvedAt });
            e.HasOne<Group>().WithMany().HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Student>().WithMany().HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAttendance(ModelBuilder b)
    {
        b.Entity<AttendanceRecord>(e =>
        {
            e.ToTable("attendance_records", "attendance");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.ClassSessionId, x.StudentId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.StudentId, x.RecordedAt });
            e.HasOne<ClassSession>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.ClassSessionId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureExams(ModelBuilder b)
    {
        b.Entity<Exam>(e =>
        {
            e.ToTable("exams", "exams");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(250).IsRequired();
            e.Property(x => x.Instructions).HasMaxLength(4000);
            e.Property(x => x.TotalMarks).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Source).HasConversion<string>().HasMaxLength(32);
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.GroupId, x.Status });
            e.HasOne<Group>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AiJob>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.AiJobId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            ConfigureRowVersion(e);
        });

        b.Entity<ExamQuestion>(e =>
        {
            e.ToTable("exam_questions", "exams");
            e.HasKey(x => x.Id);
            e.Property(x => x.Text).HasColumnType("text").IsRequired();
            e.Property(x => x.Marks).HasPrecision(18, 2);
            e.Property(x => x.QuestionType).HasMaxLength(32).HasDefaultValue("short_answer").IsRequired();
            e.Property(x => x.Difficulty).HasMaxLength(16).HasDefaultValue("medium").IsRequired();
            e.Property(x => x.Options).HasColumnName("options_json").HasColumnType("jsonb");
            e.Property(x => x.AnswerKey).HasColumnType("text");
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.ExamId, x.SortOrder }).IsUnique();
            e.HasOne<Exam>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.ExamId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ExamSubmission>(e =>
        {
            e.ToTable("exam_submissions", "exams");
            e.HasKey(x => x.Id);
            e.Property(x => x.AnswersJson).HasColumnType("jsonb").IsRequired();
            e.Property(x => x.AutoScore).HasPrecision(18, 2);
            e.Property(x => x.FinalScore).HasPrecision(18, 2);
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.ExamId, x.StudentId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasOne<Exam>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.ExamId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ExamMark>(e =>
        {
            e.ToTable("exam_marks", "exams");
            e.HasKey(x => x.Id);
            e.Property(x => x.Score).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.HasIndex(x => new { x.TenantId, x.ExamId, x.StudentId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasOne<Exam>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.ExamId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ExamPrintAssignment>(e =>
        {
            e.ToTable("exam_print_assignments", "exams");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.ExamId, x.StudentId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasOne<Exam>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.ExamId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureFinance(ModelBuilder b)
    {
        b.Entity<Invoice>(e =>
        {
            e.ToTable("invoices", "finance", t =>
            {
                t.HasCheckConstraint("ck_invoices_amounts", "subtotal >= 0 AND total_amount >= 0 AND paid_amount >= 0 AND paid_amount <= total_amount");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Property(x => x.PaidAmount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.StudentId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.DueDate });
            e.HasIndex(x => new { x.TenantId, x.Status, x.DueDate });
            e.HasIndex(x => new { x.TenantId, x.IssueDate });
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Group>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            ConfigureRowVersion(e);
        });

        b.Entity<InvoiceLine>(e =>
        {
            e.ToTable("invoice_lines", "finance", t => t.HasCheckConstraint("ck_invoice_lines_amounts", "quantity > 0 AND unit_amount >= 0 AND line_amount >= 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.UnitAmount).HasPrecision(18, 2);
            e.Property(x => x.LineAmount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.InvoiceId, x.SortOrder }).IsUnique();
            e.HasOne<Invoice>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.InvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Payment>(e =>
        {
            e.ToTable("payments", "finance", t => t.HasCheckConstraint("ck_payments_amount", "amount > 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Method).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Source).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Provider).HasMaxLength(60);
            e.Property(x => x.ProviderReference).HasMaxLength(200);
            e.Property(x => x.IdempotencyKey).HasMaxLength(200);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.StudentId, x.Status });
            e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.PaidAt });
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            ConfigureRowVersion(e);
        });

        b.Entity<PaymentAllocation>(e =>
        {
            e.ToTable("payment_allocations", "finance", t => t.HasCheckConstraint("ck_payment_allocations_amounts", "amount > 0 AND reversed_amount >= 0 AND reversed_amount <= amount"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.ReversedAmount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TenantId, x.PaymentId, x.InvoiceId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasOne<Payment>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.PaymentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Invoice>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.InvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ReversalAllocation>(e =>
        {
            e.ToTable("reversal_allocations", "finance",
                t => t.HasCheckConstraint("ck_reversal_allocations_amount", "amount > 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TenantId, x.ReversalId, x.PaymentAllocationId }).IsUnique();
            e.HasOne<Reversal>().WithMany()
                .HasForeignKey(x => x.ReversalId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PaymentAllocation>().WithMany()
                .HasForeignKey(x => x.PaymentAllocationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Reversal>(e =>
        {
            e.ToTable("reversals", "finance", t => t.HasCheckConstraint("ck_reversals_amount", "amount > 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
            e.Property(x => x.ProviderReference).HasMaxLength(200);
            e.Property(x => x.IdempotencyKey).HasMaxLength(200);
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.PaymentId });
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
            e.HasIndex(x => new { x.TenantId, x.IdempotencyKey })
                .IsUnique()
                .HasFilter("\"idempotency_key\" IS NOT NULL");
            e.HasOne<Payment>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.PaymentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Invoice>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.InvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<PaymentAttempt>(e =>
        {
            e.ToTable("payment_attempts", "finance", t => t.HasCheckConstraint("ck_payment_attempts_amount", "amount > 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Provider).HasMaxLength(60).IsRequired();
            e.Property(x => x.ProviderOrderId).HasMaxLength(200).IsRequired();
            e.Property(x => x.ProviderEventId).HasMaxLength(200);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.RequestJson).HasColumnType("jsonb");
            e.Property(x => x.ResponseJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.TenantId, x.Provider, x.ProviderOrderId }).IsUnique();
            e.HasIndex(x => new { x.Provider, x.ProviderOrderId });
            e.HasIndex(x => new { x.Provider, x.Status, x.UpdatedAt });
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasOne<Payment>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.PaymentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ReconciliationRecord>(e =>
        {
            e.ToTable("reconciliation_records", "finance");
            e.HasKey(x => x.Id);
            e.Property(x => x.Provider).HasMaxLength(60).IsRequired();
            e.Property(x => x.ProviderEventId).HasMaxLength(200).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.DetailsJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.TenantId, x.Provider, x.ProviderEventId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasOne<Payment>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.PaymentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PaymentAttempt>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.PaymentAttemptId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Receipt>(e =>
        {
            e.ToTable("receipts", "finance");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReceiptNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.SnapshotJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.TenantId, x.ReceiptNumber }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.PaymentId }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasOne<Payment>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.PaymentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Expense>(e =>
        {
            e.ToTable("expenses", "finance", t => t.HasCheckConstraint("ck_expenses_amount", "amount > 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Category).HasMaxLength(120).IsRequired();
            e.Property(x => x.Vendor).HasMaxLength(200);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.ExpenseDate });
        });
    }

    private static void ConfigureSubscriptions(ModelBuilder b)
    {
        b.Entity<SubscriptionPlan>(e =>
        {
            e.ToTable("plans", "subscriptions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.MonthlyPrice).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<TenantSubscription>(e =>
        {
            e.ToTable("tenant_subscriptions", "subscriptions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => x.TenantId).IsUnique();
            e.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
            ConfigureRowVersion(e);
        });

        b.Entity<SubscriptionInvoice>(e =>
        {
            e.ToTable("invoices", "subscriptions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Number).HasMaxLength(40).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.ProviderReference).HasMaxLength(200);
            e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasOne<TenantSubscription>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.SubscriptionId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureNotifications(ModelBuilder b)
    {
        b.Entity<Notification>(e =>
        {
            e.ToTable("notifications", "notifications");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.TenantId, x.StudentId, x.Channel, x.CreatedAt });
            e.Property(x => x.Channel).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Recipient).HasMaxLength(320).IsRequired();
            e.Property(x => x.Template).HasMaxLength(120).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(300);
            e.Property(x => x.Body).HasMaxLength(8000).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.ProviderMessageId).HasMaxLength(300);
            e.Property(x => x.Error).HasMaxLength(2000);
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt });
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CommunicationPreference>(e =>
        {
            e.ToTable("communication_preferences", "notifications");
            e.HasKey(x => x.Id);
            e.Property(x => x.Channel).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => new { x.TenantId, x.StudentId, x.Channel }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasOne<Student>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.StudentId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureLearning(ModelBuilder b)
    {
        b.Entity<AiJob>(e =>
        {
            e.ToTable("ai_jobs", "learning");
            e.HasKey(x => x.Id);
            e.Property(x => x.JobType).HasMaxLength(60).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.InputJson).HasColumnType("jsonb").IsRequired();
            e.Property(x => x.OutputJson).HasColumnType("jsonb");
            e.Property(x => x.Model).HasMaxLength(120);
            e.Property(x => x.CostUsd).HasPrecision(18, 6);
            e.Property(x => x.Error).HasMaxLength(4000);
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.GroupId, x.CreatedAt });
            e.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAt });
            e.HasIndex(x => new { x.TenantId, x.RetentionDeleteAfter });
            e.HasOne<Group>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<FileObject>(e =>
        {
            e.ToTable("file_objects", "platform");
            e.HasKey(x => x.Id);
            e.Property(x => x.Bucket).HasMaxLength(200).IsRequired();
            e.Property(x => x.ObjectKey).HasMaxLength(500).IsRequired();
            e.Property(x => x.FileName).HasMaxLength(300).IsRequired();
            e.Property(x => x.ExtractedText);
            e.Property(x => x.ContentType).HasMaxLength(200).IsRequired();
            e.Property(x => x.Checksum).HasMaxLength(128);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => new { x.TenantId, x.Bucket, x.ObjectKey }).IsUnique();
            e.HasAlternateKey(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.GroupId });
            e.HasOne<Group>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<VideoAsset>(e =>
        {
            e.ToTable("video_assets", "learning");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(250).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.HasIndex(x => new { x.TenantId, x.Id }).IsUnique();
            e.HasOne<FileObject>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.FileObjectId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Group>().WithMany()
                .HasForeignKey(x => new { x.TenantId, x.GroupId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private void ConfigurePlatform(ModelBuilder b)
    {
        b.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs", "platform");
            e.HasKey(x => x.Id);
            e.Property(x => x.ActorType).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Action).HasMaxLength(120).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(120).IsRequired();
            e.Property(x => x.OldValuesJson).HasColumnType("jsonb");
            e.Property(x => x.NewValuesJson).HasColumnType("jsonb");
            e.Property(x => x.IpHash).HasMaxLength(64);
            e.Property(x => x.TraceId).HasMaxLength(64);
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
            e.HasIndex(x => new { x.ActorUserId, x.CreatedAt });
        });

        b.Entity<OutboxEvent>(e =>
        {
            e.ToTable("outbox_events", "platform");
            e.HasKey(x => x.Id);
            e.Property(x => x.EventType).HasMaxLength(160).IsRequired();
            e.Property(x => x.AggregateType).HasMaxLength(120).IsRequired();
            e.Property(x => x.PayloadJson).HasColumnType("jsonb").IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.LastError).HasMaxLength(4000);
            e.HasIndex(x => new { x.Status, x.OccurredAt });
            e.HasIndex(x => new { x.TenantId, x.OccurredAt });
        });

        b.Entity<BackgroundJob>(e =>
        {
            e.ToTable("background_jobs", "platform");
            e.HasKey(x => x.Id);
            e.Property(x => x.JobType).HasMaxLength(120).IsRequired();
            e.Property(x => x.PayloadJson).HasColumnType("jsonb").IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.LeaseOwner).HasMaxLength(120);
            e.Property(x => x.LastError).HasMaxLength(4000);
            e.Property(x => x.IdempotencyKey).HasMaxLength(200);
            e.HasIndex(x => new { x.Status, x.ScheduledAt, x.NextAttemptAt });
            e.HasIndex(x => new { x.Status, x.LockedUntil });
            e.HasIndex(x => new { x.TenantId, x.Id });
            e.HasIndex(x => new { x.TenantId, x.IdempotencyKey });
        });

        b.Entity<IdempotencyRecord>(e =>
        {
            e.ToTable("idempotency_records", "platform");
            e.HasKey(x => x.Id);
            e.Property(x => x.Key).HasMaxLength(200).IsRequired();
            e.Property(x => x.Endpoint).HasMaxLength(200).IsRequired();
            e.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.ResponseJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.TenantId, x.Key, x.Endpoint }).IsUnique();
            e.HasIndex(x => x.ExpiresAt);
        });

        b.Entity<RetentionPolicy>(e =>
        {
            e.ToTable("retention_policies", "platform");
            e.HasKey(x => x.Id);
            e.Property(x => x.DataClass).HasMaxLength(80).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.DataClass });
        });

        b.Entity<LegalHold>(e =>
        {
            e.ToTable("legal_holds", "platform");
            e.HasKey(x => x.Id);
            e.Property(x => x.EntityType).HasMaxLength(120).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
            e.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId });
        });

        b.Entity<RetentionRun>(e =>
        {
            e.ToTable("retention_runs", "platform");
            e.HasKey(x => x.Id);
            e.Property(x => x.DataClass).HasMaxLength(80).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.DetailsJson).HasColumnType("jsonb");
            e.HasIndex(x => new { x.TenantId, x.StartedAt });
        });

        var seedAt = new DateTimeOffset(2026, 10, 27, 0, 0, 0, TimeSpan.Zero);
        b.Entity<SubscriptionPlan>().HasData(
            new SubscriptionPlan
            {
                Id = Guid.Parse("10000000-0000-0000-0000-000000000001"),
                Code = "starter",
                Name = "Starter",
                MonthlyPrice = 0m,
                Currency = "EGP",
                AiMonthlyQuota = 50,
                MaxStudents = 200,
                MaxStaff = 2,
                IsActive = true,
                CreatedAt = seedAt,
                UpdatedAt = seedAt
            },
            new SubscriptionPlan
            {
                Id = Guid.Parse("10000000-0000-0000-0000-000000000002"),
                Code = "center",
                Name = "Education Center",
                MonthlyPrice = 0m,
                Currency = "EGP",
                AiMonthlyQuota = 500,
                MaxStudents = 5000,
                MaxStaff = 25,
                IsActive = true,
                CreatedAt = seedAt,
                UpdatedAt = seedAt
            });
    }

    private void ApplyQueryFilters(ModelBuilder b)
    {
        b.Entity<User>().HasQueryFilter(_ => true);
        b.Entity<Session>().HasQueryFilter(_ => true);
        b.Entity<PasswordResetToken>().HasQueryFilter(_ => true);
        b.Entity<EmailVerificationToken>().HasQueryFilter(_ => true);
        b.Entity<PlatformOperator>().HasQueryFilter(_ => true);
        b.Entity<SubscriptionPlan>().HasQueryFilter(_ => true);

        b.Entity<Tenant>().HasQueryFilter(e => e.Id == CurrentTenant);
        b.Entity<Membership>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Invitation>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<TenantSequence>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Student>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Group>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Enrollment>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<ClassSession>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<GroupAnnouncement>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<GroupAssignment>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<GroupAssignmentSubmission>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<GroupOperationalSignal>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<AttendanceRecord>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Exam>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<ExamQuestion>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<ExamMark>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<ExamSubmission>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<ExamPrintAssignment>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Invoice>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<InvoiceLine>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Payment>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<PaymentAllocation>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Reversal>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<ReversalAllocation>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<PaymentAttempt>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<ReconciliationRecord>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Receipt>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Expense>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<TenantSubscription>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<SubscriptionInvoice>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<Notification>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<CommunicationPreference>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<AiJob>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<FileObject>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<VideoAsset>().HasQueryFilter(e => e.TenantId == CurrentTenant);

        b.Entity<AuditLog>().HasQueryFilter(e => e.TenantId == CurrentTenant || (e.TenantId == null && IsPlatform));
        b.Entity<OutboxEvent>().HasQueryFilter(e => e.TenantId == CurrentTenant || (e.TenantId == null && IsPlatform));
        b.Entity<BackgroundJob>().HasQueryFilter(e => e.TenantId == CurrentTenant || (e.TenantId == null && IsPlatform));
        b.Entity<IdempotencyRecord>().HasQueryFilter(e => e.TenantId == CurrentTenant);
        b.Entity<RetentionPolicy>().HasQueryFilter(e => e.TenantId == CurrentTenant || (e.TenantId == null && IsPlatform));
        b.Entity<LegalHold>().HasQueryFilter(e => e.TenantId == CurrentTenant || (e.TenantId == null && IsPlatform));
        b.Entity<RetentionRun>().HasQueryFilter(e => e.TenantId == CurrentTenant || (e.TenantId == null && IsPlatform));
    }

    public override int SaveChanges()
    {
        ApplyTenantAndTimestampRules();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyTenantAndTimestampRules();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ApplyTenantAndTimestampRules()
    {
        var now = clock.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            if (entry.Entity is ITenantOwned owned)
            {
                if (entry.State == EntityState.Added && owned.TenantId == Guid.Empty)
                {
                    owned.TenantId = CurrentTenant ?? throw new TenantContextRequiredException();
                }

                if (!IsPlatform && CurrentTenant is not null && owned.TenantId != CurrentTenant)
                {
                    throw new DomainException("TENANT_MISMATCH", "A write attempted to cross tenant boundaries.");
                }

                if (!IsPlatform && CurrentTenant is null)
                {
                    throw new TenantContextRequiredException();
                }
            }

            if (entry.Entity is TenantEntity tenantEntity)
            {
                if (entry.State == EntityState.Added)
                {
                    tenantEntity.CreatedAt = tenantEntity.CreatedAt == default ? now : tenantEntity.CreatedAt;
                }
                tenantEntity.UpdatedAt = now;
            }
            else if (entry.Entity is GlobalEntity globalEntity)
            {
                if (entry.State == EntityState.Added)
                {
                    globalEntity.CreatedAt = globalEntity.CreatedAt == default ? now : globalEntity.CreatedAt;
                }
                globalEntity.UpdatedAt = now;
            }
            else if (entry.Entity is Tenant)
            {
                var tenant = (Tenant)entry.Entity;
                if (entry.State == EntityState.Added)
                {
                    tenant.CreatedAt = tenant.CreatedAt == default ? now : tenant.CreatedAt;
                }
                tenant.UpdatedAt = now;
            }
            else if (entry.Entity is SubscriptionPlan plan)
            {
                if (entry.State == EntityState.Added)
                {
                    plan.CreatedAt = plan.CreatedAt == default ? now : plan.CreatedAt;
                }
                plan.UpdatedAt = now;
            }
            else if (entry.Entity is RetentionPolicy policy)
            {
                if (entry.State == EntityState.Added)
                {
                    policy.CreatedAt = policy.CreatedAt == default ? now : policy.CreatedAt;
                }
                policy.UpdatedAt = now;
            }
            else if (entry.Entity is AuditLog audit)
            {
                audit.CreatedAt = audit.CreatedAt == default ? now : audit.CreatedAt;
            }
            else if (entry.Entity is OutboxEvent outbox)
            {
                outbox.OccurredAt = outbox.OccurredAt == default ? now : outbox.OccurredAt;
            }
            else if (entry.Entity is BackgroundJob job)
            {
                job.CreatedAt = job.CreatedAt == default ? now : job.CreatedAt;
            }
            else if (entry.Entity is IdempotencyRecord idempotency)
            {
                idempotency.CreatedAt = idempotency.CreatedAt == default ? now : idempotency.CreatedAt;
            }
            else if (entry.Entity is RetentionRun run)
            {
                run.StartedAt = run.StartedAt == default ? now : run.StartedAt;
            }
        }
    }

    private static void ConfigureRowVersion<TEntity>(EntityTypeBuilder<TEntity> builder) where TEntity : class
    {
        // Npgsql maps a uint row-version property named xmin to the PostgreSQL
        // xmin system column. Do not rename it in ApplySnakeCaseNames or Npgsql
        // will emit a real application column that never changes.
        builder.Property<uint>("xmin").IsRowVersion();
    }

    private static void ApplySnakeCaseNames(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            var tableName = entity.GetTableName();
            if (!string.IsNullOrWhiteSpace(tableName))
            {
                entity.SetTableName(ToSnakeCase(tableName));
            }

            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.GetColumnName()));
            }

            foreach (var key in entity.GetKeys())
            {
                key.SetName(ToSnakeCase(key.GetName()));
            }

            foreach (var index in entity.GetIndexes())
            {
                index.SetDatabaseName(ToSnakeCase(index.GetDatabaseName()));
            }

            foreach (var foreignKey in entity.GetForeignKeys())
            {
                foreignKey.SetConstraintName(ToSnakeCase(foreignKey.GetConstraintName()));
            }
        }
    }

    private static string? ToSnakeCase(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var builder = new StringBuilder(value.Length + 8);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsUpper(c))
            {
                if (i > 0 && value[i - 1] is not '_' and not '.')
                {
                    builder.Append('_');
                }
                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Replace("__", "_");
    }
}
