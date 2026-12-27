namespace EInvoice.Core.Tests;

public class TaxTests
{
    private static BillingDocument SampleDocument()
    {
        var document = new BillingDocument();
        TestData.AddSampleLines(document);
        return document;
    }

    [Fact]
    public void Rounds_VAT_once_per_rate()
    {
        var totals = TaxRules.Calculate(SampleDocument(), TestData.Company());

        // 227.50 − 22.75 discount, and 41.875 rounded to 41.88
        Assert.Equal(204.75m + 41.88m, totals.Groups[0].Basis);
        Assert.Equal(46.86m, totals.Groups[0].Tax);
        Assert.Equal(1.75m, totals.Groups[1].Tax);
        Assert.Equal(320.23m, totals.Gross);
    }

    [Fact]
    public void Small_businesses_charge_no_VAT()
    {
        var totals = TaxRules.Calculate(SampleDocument(), TestData.Company(smallBusiness: true));

        Assert.Equal(0, totals.Tax);
        Assert.Equal(TaxCategory.E, Assert.Single(totals.Groups).Category);
    }
}
