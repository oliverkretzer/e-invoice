using EInvoice.Core.Resources;

namespace EInvoice.Core.Tests;

/// <summary>Figures by payment date and VAT per month.</summary>
public class PaymentTests : StoreTestBase
{
    [Fact]
    public void Payments_count_in_the_year_they_arrive()
    {
        var invoice = Billing.Issue(Draft()).Document;
        Assert.Equal(0, Billing.Received(2026));

        Billing.SetPaid(invoice, new(2027, 1, 5));

        Assert.Equal(0, Billing.Received(2026));
        Assert.Equal(320.23m, Billing.Received(2027));
    }

    [Fact]
    public void Cancelling_a_paid_invoice_counts_as_a_refund_on_that_day()
    {
        var invoice = Billing.Issue(Draft()).Document;
        Billing.SetPaid(invoice, Today);
        Today = new(2027, 2, 1);
        Billing.Cancel(invoice);

        Assert.Equal(320.23m, Billing.Received(2026));
        Assert.Equal(-320.23m, Billing.Received(2027));
    }

    [Fact]
    public void Cancelling_an_unpaid_invoice_is_not_a_refund()
    {
        Billing.Cancel(Billing.Issue(Draft()).Document);

        Assert.Equal(0, Billing.Received(2026));
    }

    [Fact]
    public void VAT_is_listed_by_payment_and_by_service_date()
    {
        var draft = Draft();
        draft.ServiceFrom = new(2026, 10, 1);
        draft.ServiceTo = new(2026, 11, 30);
        Billing.SetPaid(Billing.Issue(draft).Document, new(2026, 12, 27));

        var months = VatReport.Create(Store.Documents(), Billing.Company, 2026);

        Assert.Equal(12, months.Count);
        Assert.Equal(new VatFigures(246.63m, 46.86m, 24.99m, 1.75m, 0), months[10].ByService);
        Assert.Equal(new VatFigures(0, 0, 0, 0, 0), months[10].ByPayment);
        Assert.Equal(new VatFigures(246.63m, 46.86m, 24.99m, 1.75m, 0), months[11].ByPayment);
    }

    [Fact]
    public void A_corrected_invoice_counts_once_in_its_service_period()
    {
        var draft = Draft();
        draft.ServiceFrom = new(2026, 11, 30);
        var original = Billing.Issue(draft).Document;
        Today = new(2027, 1, 10);
        Billing.Issue(Billing.Correct(original).Draft);

        Assert.Equal(46.86m, VatReport.Create(Store.Documents(), Billing.Company, 2026)[10].ByService.Tax19);
        Assert.All(VatReport.Create(Store.Documents(), Billing.Company, 2027), m => Assert.Equal(0, m.ByService.Tax19));
    }

    [Fact]
    public void Revenue_without_VAT_has_its_own_column()
    {
        var draft = Draft();
        draft.TaxCase = TaxCase.Education;
        Billing.Issue(draft);

        Assert.Equal(new VatFigures(0, 0, 0, 0, 271.62m), VatReport.Create(Store.Documents(), Billing.Company, 2026)[11].ByService);
    }

    [Fact]
    public void The_Excel_export_contains_payments_of_older_invoices()
    {
        var invoice = Billing.Issue(Draft()).Document;
        Billing.SetPaid(invoice, new(2027, 3, 5));

        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(ExcelExporter.Export(Store.Documents(), Billing.Company, 2027)));

        Assert.Equal(1, workbook.Worksheet(GermanTexts.ExcelInvoicesSheet).LastRowUsed()!.RowNumber());
        var payments = workbook.Worksheet(GermanTexts.ExcelPaymentsSheet);
        Assert.Equal(invoice.Number, payments.Cell(2, 2).GetString());
        Assert.Equal(320.23m, payments.Cell(2, 7).GetValue<decimal>());
        var vat = workbook.Worksheet(GermanTexts.ExcelVatSheet);
        var firstQuarter = vat.RowsUsed().Single(r => r.Cell(1).GetString() == "1. Quartal");
        Assert.Equal(46.86m, firstQuarter.Cell(3).GetValue<decimal>());
    }

    [Fact]
    public void The_years_include_those_of_payments_and_services()
    {
        var draft = Draft();
        draft.ServiceFrom = new(2025, 12, 1);
        Billing.SetPaid(Billing.Issue(draft).Document, new(2027, 1, 5));

        Assert.Equal([2027, 2026, 2025], ExcelExporter.Years(Store.Documents()));
    }
}
