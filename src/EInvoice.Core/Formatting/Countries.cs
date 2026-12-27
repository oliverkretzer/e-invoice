using System.Globalization;
using EInvoice.Core.Resources;

namespace EInvoice.Core;

public static class Countries
{
    private static readonly string[] Codes =
    [
        "DE", "AT", "CH", "BE", "BG", "CY", "CZ", "DK", "EE", "ES", "FI", "FR", "GB", "GR", "HR", "HU",
        "IE", "IT", "LI", "LT", "LU", "LV", "MT", "NL", "PL", "PT", "RO", "SE", "SI", "SK", "US",
    ];

    private static readonly string[] CodesOutsideEu = ["CH", "GB", "LI", "US"];

    /// <summary>Unknown and missing codes count as EU, so that nobody is treated as a foreign customer by mistake.</summary>
    public static bool IsInEu(string code) => !CodesOutsideEu.Contains(code.Trim().ToUpperInvariant());

    /// <summary>Codes and names in the UI language: the German-speaking countries first, the rest in alphabetical order.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> All =>
    [
        .. Codes.Take(3).Select(Entry),
        .. Codes.Skip(3).Select(Entry).OrderBy(c => c.Value, StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true)),
    ];

    /// <summary>The last line of a postal address abroad: the German country name in capitals. Null within Germany.</summary>
    public static string? AddressLine(string code) =>
        code is "DE" or "" ? null : Name(code, German.Culture).ToUpper(German.Culture);

    private static KeyValuePair<string, string> Entry(string code) => new(code, Name(code, CultureInfo.CurrentUICulture));

    private static string Name(string code, CultureInfo culture) => Messages.ResourceManager.GetString("Country" + code, culture) ?? code;
}
