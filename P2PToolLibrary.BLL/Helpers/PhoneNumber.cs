// CHANGED: Single source of truth for Egyptian mobile validation and
// normalisation, so one number can never be stored in two different forms.
using System.Text.RegularExpressions;

namespace BLL.Helpers;

public static class PhoneNumber
{
    // Accepts 01xxxxxxxxx | 1xxxxxxxxx | +201xxxxxxxxx | 00201xxxxxxxxx
    private static readonly Regex MobilePattern =
        new(@"^(?:\+?20|0020|0)?(1[0125]\d{8})$", RegexOptions.Compiled);

    /// <summary>True when the value is a valid Egyptian mobile number.</summary>
    public static bool IsValid(string? raw) => Normalize(raw) is not null;

    /// <summary>Returns "+20XXXXXXXXXX", or null when the value is not a valid Egyptian mobile.</summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var digits = raw.Trim().Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "");
        var match = MobilePattern.Match(digits);
        if (!match.Success) return null;

        return "+20" + match.Groups[1].Value;
    }
}
