using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace EInvoice.Core;

public static partial class Bank
{
    /// <summary>Removes spaces from an IBAN or BIC and converts it to upper case.</summary>
    public static string Clean(string code) => Whitespace().Replace(code, "").ToUpperInvariant();

    /// <summary>Formats an IBAN in groups of four characters.</summary>
    public static string Pretty(string iban) => GroupOfFour().Replace(Clean(iban), "$0 ");

    public static bool IsValidIban(string iban)
    {
        iban = Clean(iban);
        if (!IbanShape().IsMatch(iban))
            return false;
        if (iban.StartsWith("DE", StringComparison.Ordinal) && iban.Length != 22)
            return false;
        // ISO 13616: move the first four characters to the end, replace letters by numbers, modulo 97 must be 1
        var digits = string.Concat((iban[4..] + iban[..4]).Select(c => char.IsLetter(c) ? (c - 'A' + 10).ToString() : c.ToString()));
        return BigInteger.Parse(digits) % 97 == 1;
    }

    /// <summary>Content of the payment QR code for banking apps ("GiroCode", EPC069-12). Null if no valid code is possible.</summary>
    public static string? GiroCode(Company payee, decimal amount, string reference)
    {
        if (amount is < 0.01m or > 999_999_999.99m || !IsValidIban(payee.Iban))
            return null;
        return string.Join('\n',
            "BCD",
            "002",
            "1",
            "SCT",
            Clean(payee.Bic),
            Truncate(payee.Name.Trim(), 70),
            Clean(payee.Iban),
            "EUR" + amount.ToString("0.00", CultureInfo.InvariantCulture),
            "",
            "",
            Truncate(reference, 140));
    }

    private static string Truncate(string text, int length) => text.Length > length ? text[..length] : text;

    [GeneratedRegex(@"\s")]
    private static partial Regex Whitespace();

    [GeneratedRegex(".{4}(?=.)")]
    private static partial Regex GroupOfFour();

    [GeneratedRegex(@"^[A-Z]{2}\d{2}[A-Z0-9]{11,30}$")]
    private static partial Regex IbanShape();
}
