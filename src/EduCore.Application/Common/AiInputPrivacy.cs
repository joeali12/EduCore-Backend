using System.Text.RegularExpressions;
using EduCore.Domain.Common;

namespace EduCore.Application.Common;

/// <summary>
/// Fail-closed check applied to every AI prompt field before a job is stored or
/// sent to a provider. It intentionally detects only machine-recognizable
/// identifiers (email, phone, student code, and labelled identifier fields);
/// free-form names cannot be detected reliably and remain a documented
/// operational and legal review item.
/// </summary>
public static class AiInputPrivacy
{
    private static readonly Regex EmailPattern = new(
        @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SeparatedPhonePattern = new(
        @"(?<!\d)(?:\+\d{1,3}[\s.\-]?)?(?:\(\d{1,4}\)[\s.\-]?)?\d{2,4}(?:[\s.\-]\d{2,4}){2,3}(?!\d)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex CompactInternationalPhonePattern = new(
        @"(?<!\d)\+\d{7,15}(?!\d)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex EgyptianMobilePattern = new(
        @"(?<!\d)01[0125]\d{8}(?!\d)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex StudentCodePattern = new(
        @"\bSTU[-\s]?\d{3,}\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex LabelledIdentifierPattern = new(
        @"\b(?:student|guardian|parent)\s*(?:id|code|number|phone|mobile|email|name)\b\s*[:=]|\b(?:national|passport|iqama)\s*(?:id|number)?\b\s*[:=]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static void EnsureAllowed(params string?[] values)
    {
        foreach (var value in values)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            if (EmailPattern.IsMatch(value) ||
                SeparatedPhonePattern.IsMatch(value) ||
                CompactInternationalPhonePattern.IsMatch(value) ||
                EgyptianMobilePattern.IsMatch(value) ||
                StudentCodePattern.IsMatch(value) ||
                LabelledIdentifierPattern.IsMatch(value))
            {
                // Never include the offending text in the exception or logs.
                throw new DomainException("AI_INPUT_PERSONAL_DATA",
                    "AI generation input appears to contain student or guardian personal data. " +
                    "Remove names, contact details, and student identifiers before generating.");
            }
        }
    }
}
