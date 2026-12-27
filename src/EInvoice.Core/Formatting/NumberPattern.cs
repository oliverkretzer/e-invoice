using System.Text.RegularExpressions;

namespace EInvoice.Core;

/// <summary>Patterns for document numbers such as "RE-{YYYY}-{NNNN}".</summary>
public static partial class NumberPattern
{
    /// <summary>A valid pattern has exactly one counter and no unknown placeholders.</summary>
    public static bool IsValid(string pattern) =>
        Counter().Count(pattern) == 1 && Format(pattern, DateOnly.MinValue, 1).IndexOfAny(['{', '}']) < 0;

    public static string Format(string pattern, DateOnly date, int number) =>
        Counter().Replace(pattern, m => number.ToString().PadLeft(m.Groups[1].Length, '0'))
            .Replace("{YYYY}", date.Year.ToString("0000"))
            .Replace("{YY}", (date.Year % 100).ToString("00"))
            .Replace("{MM}", date.Month.ToString("00"));

    /// <summary>If the pattern contains the year, counting starts over every year.</summary>
    public static string Scope(string pattern, DateOnly date) => pattern.Contains("{YY") ? date.Year.ToString() : "all";

    [GeneratedRegex(@"\{(N+)\}")]
    private static partial Regex Counter();
}
