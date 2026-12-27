using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop;

/// <summary>Options for combo boxes: the key is the value, the value is the label.</summary>
public static class Choices
{
    public static IReadOnlyList<KeyValuePair<decimal, string>> VatRates { get; } =
        [.. TaxRules.Rates.Select(rate => KeyValuePair.Create(rate, $"{rate} %"))];

    private static IReadOnlyList<KeyValuePair<TaxCase, string>> TaxCases { get; } =
    [
        new(TaxCase.Normal, Strings.TaxCaseNormal),
        new(TaxCase.ReverseCharge, Strings.TaxCaseReverseCharge),
        new(TaxCase.IntraCommunity, Strings.TaxCaseIntraCommunity),
        new(TaxCase.ThirdCountryService, Strings.TaxCaseThirdCountryService),
        new(TaxCase.Education, Strings.TaxCaseEducation),
    ];

    public static IReadOnlyList<KeyValuePair<TaxCase, string>> TaxCasesFor(Company seller) =>
        [.. TaxCases.Where(choice => TaxRules.IsAllowed(choice.Key, seller))];

    public static IReadOnlyList<KeyValuePair<OutputFormat, string>> Formats { get; } =
    [
        new(OutputFormat.Pdf, "PDF"),
        new(OutputFormat.Zugferd, Strings.FormatZugferd),
        new(OutputFormat.XRechnung, Strings.FormatXRechnung),
    ];

    public static IReadOnlyList<KeyValuePair<int, string>> Intervals { get; } =
    [
        new(1, Strings.IntervalMonthly),
        new(3, Strings.IntervalQuarterly),
        new(6, Strings.IntervalHalfYearly),
        new(12, Strings.IntervalYearly),
    ];
}
