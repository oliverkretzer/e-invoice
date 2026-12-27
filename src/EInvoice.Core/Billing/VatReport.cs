namespace EInvoice.Core;

/// <summary>Net revenue and VAT per rate, and the net revenue without VAT.</summary>
public record VatFigures(decimal Net19, decimal Tax19, decimal Net7, decimal Tax7, decimal NetWithoutVat)
{
    public static VatFigures Sum(IEnumerable<VatFigures> figures) => figures.Aggregate(new VatFigures(0, 0, 0, 0, 0), (a, b) =>
        new(a.Net19 + b.Net19, a.Tax19 + b.Tax19, a.Net7 + b.Net7, a.Tax7 + b.Tax7, a.NetWithoutVat + b.NetWithoutVat));
}

/// <summary>One month under both methods: VAT is due on payment ("Ist") or on the service ("Soll").</summary>
public record VatMonth(int Month, VatFigures ByPayment, VatFigures ByService);

public static class VatReport
{
    /// <summary>
    /// The twelve months of a year. By service, cancellations count in the period of the original invoice,
    /// so that a corrected invoice is not counted twice.
    /// </summary>
    public static List<VatMonth> Create(IReadOnlyCollection<BillingDocument> documents, Company currentCompany, int year)
    {
        var payments = Payments.Of(documents).Where(p => p.Date.Year == year).ToLookup(p => p.Date.Month, p => p.Document);
        var services = documents
            .Where(d => d.Number != null && d.Kind != DocumentKind.Quote && ServiceDate(d).Year == year)
            .ToLookup(d => ServiceDate(d).Month);
        return [.. Enumerable.Range(1, 12).Select(month => new VatMonth(month, Figures(payments[month]), Figures(services[month])))];

        VatFigures Figures(IEnumerable<BillingDocument> group) =>
            VatFigures.Sum(group.Select(d => For(TaxRules.Calculate(d, d.Seller ?? currentCompany))));
    }

    /// <summary>The day the service was completed.</summary>
    public static DateOnly ServiceDate(BillingDocument document) => document.ServiceTo ?? document.ServiceFrom;

    private static VatFigures For(Totals totals)
    {
        var standard = totals.Groups.Where(g => g.Rate == TaxRules.StandardRate).ToList();
        var reduced = totals.Groups.Where(g => g.Rate == TaxRules.ReducedRate).ToList();
        return new(
            standard.Sum(g => g.Basis), standard.Sum(g => g.Tax),
            reduced.Sum(g => g.Basis), reduced.Sum(g => g.Tax),
            totals.Groups.Where(g => g.Rate == 0).Sum(g => g.Basis));
    }
}
