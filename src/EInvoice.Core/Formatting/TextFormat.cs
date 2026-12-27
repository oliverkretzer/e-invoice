using System.Globalization;

namespace EInvoice.Core;

public static class TextFormat
{
    /// <summary>Fills the placeholders of a resource text.</summary>
    public static string With(this string format, params object?[] args) => string.Format(CultureInfo.CurrentCulture, format, args);

    /// <summary>Joins only the parts that contain text.</summary>
    public static string JoinFilled(string separator, params string?[] parts) =>
        string.Join(separator, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));

    public static bool SameText(string a, string b) =>
        string.Equals(a.Trim(), b.Trim(), StringComparison.CurrentCultureIgnoreCase);
}
