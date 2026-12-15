using EduCore.Contracts.Common;
using EduCore.Domain.Common;

namespace EduCore.Application.Common;

public static class PermissionCatalog
{
    /// <summary>
    /// Permissions that can be held inside a tenant. Platform infrastructure
    /// permissions are deliberately absent: an owner is not a platform operator.
    /// </summary>
    public static readonly IReadOnlyList<string> Tenant =
    [
        PermissionNames.StudentsRead,
        PermissionNames.StudentsRosterRead,
        PermissionNames.StudentsParentsRead,
        PermissionNames.StudentsWrite,
        PermissionNames.GroupsRead,
        PermissionNames.GroupsWrite,
        PermissionNames.AttendanceRead,
        PermissionNames.AttendanceWrite,
        PermissionNames.ExamsRead,
        PermissionNames.ExamsWrite,
        PermissionNames.ExamsGrade,
        PermissionNames.ExamsApprove,
        PermissionNames.FinanceRead,
        PermissionNames.FinanceWrite,
        PermissionNames.ReportsRead,
        PermissionNames.FilesUpload,
        PermissionNames.FilesRead,
        PermissionNames.ContentRead,
        PermissionNames.ContentWrite,
        PermissionNames.AlertsRead,
        PermissionNames.AlertsWrite,
        PermissionNames.AiGenerate,
        PermissionNames.UsersManage,
        PermissionNames.SettingsManage,
        PermissionNames.NotificationsSend,
        PermissionNames.SubscriptionsRead
    ];

    public static readonly IReadOnlyList<string> Platform =
    [
        PermissionNames.PlatformTenants,
        PermissionNames.PlatformOps
    ];

    public static readonly IReadOnlyList<string> All = [.. Tenant, .. Platform];

    public static IReadOnlyList<string> ForRole(MembershipRole role) => role switch
    {
        MembershipRole.Owner => Tenant,
        MembershipRole.Secretary =>
        [
            PermissionNames.FinanceRead,
            PermissionNames.FinanceWrite,
            PermissionNames.ReportsRead,
            PermissionNames.NotificationsSend,
            PermissionNames.AlertsRead,
            PermissionNames.AiGenerate,
            PermissionNames.StudentsRosterRead,
            PermissionNames.StudentsWrite,
            PermissionNames.GroupsRead
        ],
        MembershipRole.Teacher =>
        [
            PermissionNames.GroupsRead,
            PermissionNames.StudentsRosterRead,
            PermissionNames.AttendanceRead,
            PermissionNames.AttendanceWrite,
            PermissionNames.ExamsRead,
            PermissionNames.ExamsWrite,
            PermissionNames.ExamsGrade,
            PermissionNames.ExamsApprove,
            PermissionNames.FilesRead,
            PermissionNames.ContentRead,
            PermissionNames.AlertsRead,
            PermissionNames.AlertsWrite,
            PermissionNames.AiGenerate
        ],
        MembershipRole.Student =>
        [
            PermissionNames.GroupsRead,
            PermissionNames.ContentRead,
            PermissionNames.FilesRead,
            PermissionNames.FilesUpload,
            PermissionNames.ExamsRead,
            PermissionNames.AiGenerate
        ],
        _ => []
    };

    public static IReadOnlyList<string> AllowedForRole(MembershipRole role) => role switch
    {
        MembershipRole.Owner => Tenant,
        MembershipRole.Secretary => ForRole(MembershipRole.Secretary),
        MembershipRole.Teacher =>
        [
            PermissionNames.GroupsRead,
            PermissionNames.StudentsRosterRead,
            PermissionNames.StudentsParentsRead,
            PermissionNames.AttendanceRead,
            PermissionNames.AttendanceWrite,
            PermissionNames.ExamsRead,
            PermissionNames.ExamsWrite,
            PermissionNames.ExamsGrade,
            PermissionNames.ExamsApprove,
            PermissionNames.FilesUpload,
            PermissionNames.FilesRead,
            PermissionNames.ContentRead,
            PermissionNames.ContentWrite,
            PermissionNames.NotificationsSend,
            PermissionNames.AlertsRead,
            PermissionNames.AlertsWrite,
            PermissionNames.AiGenerate
        ],
        MembershipRole.Student => ForRole(MembershipRole.Student),
        _ => []
    };

    public static bool IsKnown(string permission) => All.Contains(permission, StringComparer.Ordinal);

    /// <summary>
    /// Normalize an explicitly supplied permission list. A null list means
    /// "use the role defaults"; an empty list means "grant nothing". Unknown
    /// permission names are rejected rather than silently discarded, and an
    /// empty list must not fall back to role defaults (fail closed).
    /// </summary>
    public static List<string> Normalize(IEnumerable<string>? permissions, MembershipRole role)
    {
        if (permissions is null)
        {
            return ForRole(role).ToList();
        }

        var requested = permissions.Distinct(StringComparer.Ordinal).ToList();
        var allowed = AllowedForRole(role);
        var unknown = requested.Where(x => !IsKnown(x) || !allowed.Contains(x, StringComparer.Ordinal)).ToList();
        if (unknown.Count > 0)
        {
            throw new DomainException("INVALID_PERMISSION",
                $"Permission(s) are unknown or not allowed for the {role} role: {string.Join(", ", unknown)}.");
        }

        return requested;
    }
}

public static class Money
{
    public const string Currency = "EGP";
    public const int Scale = 2;

    public static decimal Round(decimal value) =>
        Math.Round(value, Scale, MidpointRounding.AwayFromZero);

    public static void RequirePositive(decimal value, string field)
    {
        if (value <= 0)
        {
            throw new DomainException("INVALID_AMOUNT", $"{field} must be greater than zero.");
        }
    }

    /// <summary>
    /// Monetary inputs are stored as numeric(18,2). Reject sub-cent input at the
    /// boundary instead of rounding it at different layers, which can make the
    /// stored allocations differ from the amount that was validated.
    /// </summary>
    public static void RequireScale(decimal value, string field)
    {
        if (decimal.Round(value, Scale) != value)
        {
            throw new DomainException("INVALID_AMOUNT_SCALE",
                $"{field} must have at most {Scale} decimal places.");
        }
    }

    public static void RequireEgp(string? currency)
    {
        if (!string.IsNullOrWhiteSpace(currency) && !string.Equals(currency, Currency, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("UNSUPPORTED_CURRENCY", "Only EGP is supported in the first release.");
        }
    }
}

public static class EnumValues
{
    public static T Parse<T>(string? value, T fallback) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        return TryParseDefined<T>(value, out var parsed)
            ? parsed
            : throw new DomainException("INVALID_ENUM", $"Invalid value '{value}' for {typeof(T).Name}.");
    }

    public static T ParseRequired<T>(string? value) where T : struct, Enum =>
        TryParseDefined<T>(value, out var parsed)
            ? parsed
            : throw new DomainException("INVALID_ENUM", $"Invalid value '{value}' for {typeof(T).Name}.");

    private static bool TryParseDefined<T>(string? value, out T parsed) where T : struct, Enum
    {
        parsed = default;
        // Enum.TryParse accepts comma-separated composites such as "Cash,Cash"
        // or "Active,Inactive" and can fold them into a different defined value.
        // Domain enumerations are single-valued, so reject composites outright.
        if (string.IsNullOrWhiteSpace(value) || value.Contains(',', StringComparison.Ordinal) ||
            !Enum.TryParse<T>(value, true, out var candidate))
        {
            return false;
        }

        // Enum.TryParse accepts any numeric string, including undefined values
        // such as "999" and "-1". API callers must not be able to smuggle a
        // value that has no domain meaning past a service boundary.
        if (!Enum.IsDefined(candidate))
        {
            return false;
        }

        parsed = candidate;
        return true;
    }
}
