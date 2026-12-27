using System.Text.RegularExpressions;

namespace EInvoice.Core;

/// <summary>Parses worked time the way people type it.</summary>
public static partial class TimeInput
{
    private const int MinutesPerDay = 24 * 60;
    private const string ClockPattern = @"(\d{1,2})(?:[:.](\d{2}))?";

    /// <summary>Understands "1,5" (units), "1:30" (duration) and "8:00-9:30" or "8-9.30" (times of day).</summary>
    public static bool TryParse(string? text, string unit, out decimal quantity, out string span)
    {
        quantity = 0;
        span = "";
        text = Suffixes().Replace(text ?? "", "");

        decimal minutes;
        if (ClockRange().Match(text) is { Success: true } range)
        {
            if (!TryParseClock(range.Groups[1], range.Groups[2], out int from) || !TryParseClock(range.Groups[3], range.Groups[4], out int to) || from == to)
                return false;
            minutes = to > from ? to - from : to + MinutesPerDay - from;
            span = $"{FormatClock(from)}–{FormatClock(to)}";
        }
        else if (Duration().Match(text) is { Success: true } duration)
        {
            if (!TryParseClock(duration.Groups[1], duration.Groups[2], out int parsed))
                return false;
            minutes = parsed;
        }
        else
        {
            if (!German.TryParseNumber(text, out var units))
                return false;
            minutes = units * Units.MinutesPer(unit);
        }

        quantity = Money.Round(minutes / Units.MinutesPer(unit));
        return quantity > 0 && minutes <= MinutesPerDay;
    }

    private static bool TryParseClock(Group hourGroup, Group minuteGroup, out int minutes)
    {
        int minute = minuteGroup.Success ? int.Parse(minuteGroup.Value) : 0;
        minutes = int.Parse(hourGroup.Value) * 60 + minute;
        return minute < 60 && minutes <= MinutesPerDay;
    }

    private static string FormatClock(int minutes) => $"{minutes / 60}:{minutes % 60:00}";

    /// <summary>Whitespace and the German words people append to a time ("Uhr", "Std.", "UE").</summary>
    [GeneratedRegex(@"\s|Uhr|h$|Std\.?$|UE$", RegexOptions.IgnoreCase)]
    private static partial Regex Suffixes();

    [GeneratedRegex($"^{ClockPattern}(?:-|–|bis){ClockPattern}$")]
    private static partial Regex ClockRange();

    [GeneratedRegex(@"^(\d{1,2}):(\d{2})$")]
    private static partial Regex Duration();
}
