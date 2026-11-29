namespace EduCore.Contracts.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, string? NextCursor);

public sealed record ApiError(string Code, string Message, string? TraceId = null, IReadOnlyDictionary<string, string[]>? Details = null);

public static class PermissionNames
{
    public const string StudentsRead = "students.read";
    public const string StudentsRosterRead = "students.roster.read";
    public const string StudentsParentsRead = "students.parents.read";
    public const string StudentsWrite = "students.write";
    public const string GroupsRead = "groups.read";
    public const string GroupsWrite = "groups.write";
    public const string AttendanceRead = "attendance.read";
    public const string AttendanceWrite = "attendance.write";
    public const string ExamsRead = "exams.read";
    public const string ExamsWrite = "exams.write";
    public const string ExamsGrade = "exams.grade";
    public const string ExamsApprove = "exams.approve";
    public const string FinanceRead = "finance.read";
    public const string FinanceWrite = "finance.write";
    public const string ReportsRead = "reports.read";
    public const string FilesUpload = "files.upload";
    public const string FilesRead = "files.read";
    public const string ContentRead = "content.read";
    public const string ContentWrite = "content.write";
    public const string AlertsRead = "alerts.read";
    public const string AlertsWrite = "alerts.write";
    public const string AiGenerate = "ai.generate";
    public const string UsersManage = "users.manage";
    public const string SettingsManage = "settings.manage";
    public const string NotificationsSend = "notifications.send";
    public const string SubscriptionsRead = "subscriptions.read";
    public const string SubscriptionsWrite = "subscriptions.write";
    public const string PlatformTenants = "platform.tenants";
    public const string PlatformOps = "platform.ops";
}
