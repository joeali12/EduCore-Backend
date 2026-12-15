using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace EduCore.Infrastructure.Services;

/// <summary>
/// Students: ST-{random6}-{TeacherFirstInitial}{TeacherLastInitial}
/// Staff:    SC-{random6}-{OwnerOrTeacherInitials}
/// Initials are English capitals from Arabic or Latin names.
/// </summary>
internal static class StudentUsername
{
    public static string Build(string? subject, string studentFullName, string teacherFullName)
    {
        _ = subject;
        _ = studentFullName;
        return $"ST-{RandomSuffix(6)}-{Initials(teacherFullName)}";
    }

    public static string Staff(string actorFullName) => $"SC-{RandomSuffix(6)}-{Initials(actorFullName)}";

    public static string QrPayload(Guid studentId, string username) =>
        $"EDUCORE|{username}|{studentId:N}";

    public static string Initials(string fullName)
    {
        var parts = (fullName ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var first = parts.Length > 0 ? LatinLetter(parts[0]) : 'T';
        var last = parts.Length > 1 ? LatinLetter(parts[^1]) : (parts.Length > 0 ? LatinLetter(parts[0]) : 'E');
        if (parts.Length == 1)
        {
            last = 'E';
        }

        return $"{first}{last}";
    }

    private static char LatinLetter(string word)
    {
        foreach (var rune in word.EnumerateRunes())
        {
            if (Rune.IsLetter(rune))
            {
                var latin = Transliterate(rune.ToString());
                if (latin.Length > 0)
                {
                    return char.ToUpperInvariant(latin[0]);
                }
            }
        }

        return 'X';
    }

    private static string Transliterate(string letter)
    {
        var form = letter.Normalize(NormalizationForm.FormC);
        return form switch
        {
            "ا" or "أ" or "إ" or "آ" or "ء" => "A",
            "ب" => "B",
            "ت" or "ط" => "T",
            "ث" => "S",
            "ج" => "G",
            "ح" or "ه" or "ة" => "H",
            "خ" => "K",
            "د" or "ض" => "D",
            "ذ" or "ز" or "ظ" => "Z",
            "ر" => "R",
            "س" or "ص" => "S",
            "ش" => "S",
            "ع" => "A",
            "غ" => "G",
            "ف" => "F",
            "ق" => "Q",
            "ك" => "K",
            "ل" => "L",
            "م" => "M",
            "ن" => "N",
            "و" => "W",
            "ي" or "ى" => "Y",
            _ => char.IsLetter(form, 0)
                ? form.ToUpper(CultureInfo.InvariantCulture)
                : "X"
        };
    }

    private static string RandomSuffix(int length)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> buffer = stackalloc char[length];
        for (var i = 0; i < length; i++)
        {
            buffer[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        }

        return new string(buffer);
    }
}
