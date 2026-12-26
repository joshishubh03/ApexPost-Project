using System.Text.RegularExpressions;

namespace ApexPost.Branch.Models;

/// <summary>The tracking number format the API accepts: APX- followed by 8 digits (e.g. APX-12345678).</summary>
public static partial class TrackingNumbers
{
    public const string Prefix = "APX-";
    public const int DigitCount = 8;
    public const int Length = 12;

    public static bool IsValid(string? text) => text is not null && Pattern().IsMatch(text);

    /// <summary>Trims and upper-cases; returns null when the result is not a valid tracking number.</summary>
    public static string? Normalize(string? text)
    {
        var candidate = text?.Trim().ToUpperInvariant();
        return IsValid(candidate) ? candidate : null;
    }

    [GeneratedRegex(@"^APX-\d{8}$")]
    private static partial Regex Pattern();
}
