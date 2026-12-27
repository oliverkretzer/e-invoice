using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>VAT categories defined by EN 16931.</summary>
public enum TaxCategory
{
    /// <summary>Standard or reduced rate.</summary>
    S,
    /// <summary>Zero rated.</summary>
    Z,
    /// <summary>Exempt: small business (§ 19 UStG) or teaching (§ 4 No. 21 UStG).</summary>
    E,
    /// <summary>Reverse charge (§ 13b UStG).</summary>
    AE,
    /// <summary>Intra-Community supply.</summary>
    K,
    /// <summary>Outside the scope of VAT: services to businesses outside the EU.</summary>
    O,
}

public record TaxGroup(TaxCategory Category, decimal Rate, decimal Basis, decimal Tax);

public record Totals(decimal Net, decimal Tax, decimal Gross, IReadOnlyList<TaxGroup> Groups);

public static class TaxRules
{
    public const decimal StandardRate = 19;
    public const decimal ReducedRate = 7;
    public static readonly IReadOnlyList<decimal> Rates = [StandardRate, ReducedRate, 0];

    /// <summary>Revenue limits for small businesses under § 19 UStG, as amended in 2025.</summary>
    public const decimal SmallBusinessPreviousYearLimit = 25_000m;
    public const decimal SmallBusinessCurrentYearLimit = 100_000m;

    public static bool ShowsVat(BillingDocument document, Company seller) =>
        !seller.SmallBusiness && document.TaxCase == TaxCase.Normal;

    /// <summary>Small businesses never show VAT, but teaching stays exempt under its own rule instead of § 19 UStG.</summary>
    public static bool IsAllowed(TaxCase taxCase, Company seller) =>
        !seller.SmallBusiness || taxCase is TaxCase.Normal or TaxCase.Education;

    /// <summary>Whether the document is exempt under § 19 UStG and not under a more specific rule.</summary>
    public static bool IsSmallBusinessExempt(BillingDocument document, Company seller) =>
        seller.SmallBusiness && document.TaxCase != TaxCase.Education;

    public static (TaxCategory Category, decimal Rate) For(DocumentLine line, BillingDocument document, Company seller)
    {
        if (seller.SmallBusiness)
            return (TaxCategory.E, 0);
        return document.TaxCase switch
        {
            TaxCase.ReverseCharge => (TaxCategory.AE, 0),
            TaxCase.IntraCommunity => (TaxCategory.K, 0),
            TaxCase.Education => (TaxCategory.E, 0),
            TaxCase.ThirdCountryService => (TaxCategory.O, 0),
            _ => line.VatRate == 0 ? (TaxCategory.Z, 0) : (TaxCategory.S, line.VatRate),
        };
    }

    /// <summary>The explanation the law requires on invoices without VAT, or null if VAT is charged.</summary>
    public static string? Note(BillingDocument document, Company seller)
    {
        if (IsSmallBusinessExempt(document, seller))
            return GermanTexts.NoteSmallBusiness;
        return document.TaxCase switch
        {
            TaxCase.ReverseCharge => GermanTexts.NoteReverseCharge,
            TaxCase.IntraCommunity => GermanTexts.NoteIntraCommunity,
            TaxCase.Education => GermanTexts.NoteEducation,
            TaxCase.ThirdCountryService => GermanTexts.NoteThirdCountryService,
            _ => null,
        };
    }

    /// <summary>As EN 16931 requires, VAT is calculated on the sum per rate and not per line.</summary>
    public static Totals Calculate(BillingDocument document, Company seller)
    {
        var groups = document.FilledLines
            .GroupBy(line => For(line, document, seller))
            .Select(group =>
            {
                var basis = group.Sum(line => line.Net);
                return new TaxGroup(group.Key.Category, group.Key.Rate, basis, Money.Round(basis * group.Key.Rate / 100m));
            })
            .OrderByDescending(group => group.Rate)
            .ToList();
        var net = groups.Sum(g => g.Basis);
        var tax = groups.Sum(g => g.Tax);
        return new Totals(net, tax, net + tax, groups);
    }
}
