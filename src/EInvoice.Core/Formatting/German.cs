using System.Globalization;
using System.Text.RegularExpressions;

namespace EInvoice.Core;

/// <summary>German number and date formats. Used everywhere because the invoices themselves are German.</summary>
public static partial class German
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Alphabetical order in which umlauts sort next to their base letter.</summary>
    public static readonly StringComparer Comparer = StringComparer.Create(Culture, ignoreCase: true);

    public static string Euro(decimal value) => value.ToString("#,##0.00", Culture) + " €";
    /// <summary>Unit prices may have up to four decimal places.</summary>
    public static string Price(decimal value) => PriceNumber(value) + " €";
    public static string PriceNumber(decimal value) => value.ToString("#,##0.00##", Culture);
    public static string Number(decimal value) => value.ToString("#,##0.####", Culture);
    public static string Date(DateOnly date) => date.ToString("dd.MM.yyyy", Culture);

    /// <summary>Understands "1.234,50", "1234,5", "12.50" and "1.500" (dot as thousands separator).</summary>
    public static bool TryParseNumber(string? text, out decimal value)
    {
        value = 0;
        text = NumberNoise().Replace(text ?? "", "");
        if (text == "")
            return false;
        if (text.Contains(','))
            text = text.Replace(".", "").Replace(',', '.');
        else if (ThousandsSeparated().IsMatch(text))
            text = text.Replace(".", "");
        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Understands "3.1.2026", "3.1.26" and "3.1." (current year).</summary>
    public static bool TryParseDate(string? text, DateOnly today, out DateOnly date)
    {
        date = default;
        var match = ShortDate().Match(text?.Trim() ?? "");
        if (!match.Success)
            return false;
        int day = int.Parse(match.Groups[1].Value);
        int month = int.Parse(match.Groups[2].Value);
        int year = match.Groups[3].Success ? int.Parse(match.Groups[3].Value) : today.Year;
        if (year < 100)
            year += 2000;
        if (year < 1 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
            return false;
        date = new DateOnly(year, month, day);
        return true;
    }

    [GeneratedRegex(@"[€%\s]")]
    private static partial Regex NumberNoise();

    [GeneratedRegex(@"^-?\d{1,3}(\.\d{3})+$")]
    private static partial Regex ThousandsSeparated();

    [GeneratedRegex(@"^(\d{1,2})\.(\d{1,2})\.?(\d{2}|\d{4})?$")]
    private static partial Regex ShortDate();
}
