namespace EInvoice.Core.Tests;

public class BillingServiceTests : StoreTestBase
{
    [Fact]
    public void Issuing_assigns_numbers_and_remembers_customer_and_articles()
    {
        var (first, file) = Billing.Issue(Draft());
        var (second, _) = Billing.Issue(Draft()); // Same company, but typed again instead of picked from the list

        Assert.Equal("RE-2026-0001", first.Number);
        Assert.Equal("RE-2026-0002", second.Number);
        Assert.Single(Store.Customers());
        Assert.Equal("10001", second.Buyer.Number);
        Assert.Equal(3, Store.Articles().Count);
        Assert.Contains("320,23", PdfText(file));
    }

    [Fact]
    public void Issued_invoices_are_locked_and_archived()
    {
        var (invoice, file) = Billing.Issue(Draft());

        var changed = Store.Document(invoice.Id)!;
        changed.Lines[0].UnitPrice = 1;
        Assert.Throws<InvalidOperationException>(() => Store.Save(changed));
        Assert.Throws<InvalidOperationException>(() => Store.Delete(changed));
        Assert.Equal(file.Data, Billing.Export(Store.Document(invoice.Id)!, OutputFormat.Zugferd).Data);
    }

    [Fact]
    public void A_failed_attempt_does_not_use_up_a_number()
    {
        var incomplete = Draft();
        incomplete.Buyer.City = "";

        Assert.Throws<InvalidDocumentException>(() => Billing.Issue(incomplete));
        Assert.Equal("RE-2026-0001", Billing.Issue(Draft()).Document.Number);
    }

    [Fact]
    public void Numbering_starts_over_every_year()
    {
        Billing.Issue(Draft());
        Today = new(2027, 1, 2);
        Assert.Equal("RE-2027-0001", Billing.Issue(Draft()).Document.Number);
    }

    [Fact]
    public void Cancelling_offsets_the_original()
    {
        Store.SetCounter(DocumentKind.Invoice, TestData.Company().InvoicePattern, Today, 42);
        var (invoice, _) = Billing.Issue(Draft());
        var (cancellation, _) = Billing.Cancel(invoice);

        Assert.Equal("RE-2026-0042", invoice.Number);
        Assert.Equal("RE-2026-0043", cancellation.Number);
        Assert.Equal(-320.23m, TaxRules.Calculate(cancellation, cancellation.Seller!).Gross);
        Assert.Equal(0, Billing.Revenue(2026));
        Assert.Equal(DocumentStatus.Cancelled, Store.Document(invoice.Id)!.Status);
        Assert.Throws<InvalidOperationException>(() => Billing.Cancel(invoice));
    }

    [Fact]
    public void Correcting_cancels_the_invoice_and_creates_a_new_draft()
    {
        var (shop, _) = SaveTwoJobs();
        SaveHours(shop, 7, 2);
        SaveHours(shop, 9, 1);
        var original = Billing.Issue(Hours.CreateDraft(Hours.OpenEntries(), listDays: true)).Document;

        var (draft, cancellation, _) = Billing.Correct(original);

        Assert.Equal(DocumentStatus.Cancelled, Store.Document(original.Id)!.Status);
        Assert.Equal(original.Number, cancellation.CancelsNumber);
        Assert.Equal(DocumentStatus.Draft, Store.Document(draft.Id)!.Status);
        Assert.Equal((original.ServiceFrom, original.ServiceTo), (draft.ServiceFrom, draft.ServiceTo));
        Assert.Equal(original.Lines.Select(l => (l.Name, l.Quantity, l.UnitPrice)), draft.Lines.Select(l => (l.Name, l.Quantity, l.UnitPrice)));
        Assert.Empty(Hours.OpenEntries());
    }

    [Fact]
    public void A_corrected_invoice_gets_a_new_number_and_counts_once()
    {
        var original = Billing.Issue(Draft()).Document;
        var corrected = Billing.Issue(Billing.Correct(original).Draft).Document;

        Assert.NotEqual(original.Number, corrected.Number);
        Assert.Equal(TaxRules.Calculate(corrected, corrected.Seller!).Net, Billing.Revenue(Today.Year));
    }

    [Fact]
    public void Paid_invoices_cannot_be_corrected()
    {
        var invoice = Billing.Issue(Draft()).Document;
        Billing.SetPaid(invoice, Today);
        Assert.Throws<InvalidOperationException>(() => Billing.Correct(invoice));
    }

    [Fact]
    public void A_replaced_name_creates_a_new_customer()
    {
        Billing.Issue(Draft());
        var existing = Store.Customers().Single();
        var draft = Draft();
        draft.Buyer = Json.Clone(existing);
        draft.Buyer.Name = "Café Lindenhof";

        var issued = Billing.Issue(draft).Document;

        Assert.Equal(2, Store.Customers().Count);
        Assert.Equal("Bäckerei Schmidt GmbH", Store.Customers().Single(c => c.Id == existing.Id).Name);
        Assert.NotEqual(existing.Number, issued.Buyer.Number);
    }

    [Fact]
    public void Quotes_can_be_turned_into_invoices()
    {
        var quote = Billing.New(DocumentKind.Quote);
        quote.Buyer = TestData.Buyer();
        quote.Lines.Add(new() { Name = "Planung", UnitPrice = 100 });
        quote = Billing.Issue(quote).Document;
        var invoice = Billing.Issue(Billing.CopyAs(quote, DocumentKind.Invoice)).Document;

        Assert.Equal("AN-2026-0001", quote.Number);
        Assert.Equal("RE-2026-0001", invoice.Number);
        Assert.Throws<InvalidOperationException>(() => Billing.Export(quote, OutputFormat.XRechnung));
    }

    [Fact]
    public void Reminders_add_the_fee_to_the_amount_due()
    {
        var draft = Billing.New(DocumentKind.Invoice);
        draft.Buyer = TestData.Buyer();
        draft.Lines.Add(new() { Name = "Planung", UnitPrice = 100 });
        var invoice = Billing.Issue(draft).Document;
        Today = Today.AddDays(30);

        Assert.True(invoice.IsOverdue(Today));
        var first = Billing.Remind(invoice, Today.AddDays(7), fee: 0);
        var second = Billing.Remind(invoice, Today.AddDays(7), fee: 5);

        Assert.EndsWith(" Zahlungserinnerung.pdf", first.Name);
        Assert.Contains("119,00", PdfText(first));
        Assert.EndsWith(" Mahnung 1.pdf", second.Name);
        Assert.Contains("124,00", PdfText(second));
        Billing.SetPaid(invoice, Today);
        Assert.Equal(DocumentStatus.Paid, Store.Document(invoice.Id)!.Status);
    }

    [Fact]
    public void Series_create_each_due_draft_once()
    {
        Store.Save(new Series { Name = "Wartung", Start = new(2026, 10, 31), Template = Draft() });

        var drafts = Billing.RunSeries();

        Assert.Equal([new DateOnly(2026, 10, 31), new(2026, 11, 30)], drafts.Select(d => d.ServiceFrom));
        Assert.Equal(new DateOnly(2026, 11, 29), drafts[0].ServiceTo);
        Assert.Empty(Billing.RunSeries());
        Assert.Equal(new DateOnly(2026, 12, 31), Store.AllSeries()[0].Next);
    }

    [Fact]
    public void Tax_free_teaching_does_not_count_towards_the_small_business_limit()
    {
        Store.Save(TestData.Company(smallBusiness: true));
        var teaching = Draft();
        teaching.TaxCase = TaxCase.Education;
        Billing.SetPaid(Billing.Issue(teaching).Document, Today);
        var other = Billing.Issue(Draft()).Document;
        Billing.SetPaid(other, Today);
        var net = TaxRules.Calculate(other, other.Seller!).Net;

        Assert.Equal(net, Billing.SmallBusinessRevenue(Today.Year));
        Assert.Equal(2 * net, Billing.Revenue(Today.Year));
    }

    [Theory]
    [InlineData(DocumentKind.Invoice)]
    [InlineData(DocumentKind.Quote)]
    public void New_documents_start_tax_free_if_the_company_teaches_tax_free(DocumentKind kind)
    {
        Assert.Equal(TaxCase.Normal, Billing.New(kind).TaxCase);

        SaveTeachingCompany();

        Assert.Equal(TaxCase.Education, Billing.New(kind).TaxCase);
    }

    [Fact]
    public void Copies_keep_their_tax_case_if_the_company_teaches_tax_free()
    {
        var original = Draft();
        SaveTeachingCompany();

        Assert.Equal(TaxCase.Normal, Billing.CopyAs(original, DocumentKind.Invoice).TaxCase);
    }

    [Fact]
    public void The_small_business_limit_counts_payments_in_the_year_they_arrive()
    {
        Store.Save(TestData.Company(smallBusiness: true));
        var invoice = Billing.Issue(Draft()).Document;
        Assert.Equal(0, Billing.SmallBusinessRevenue(2026));

        Billing.SetPaid(invoice, new(2027, 1, 5));

        Assert.Equal(0, Billing.SmallBusinessRevenue(2026));
        Assert.Equal(TaxRules.Calculate(invoice, invoice.Seller!).Net, Billing.SmallBusinessRevenue(2027));
        Billing.Cancel(invoice);
        Assert.Equal(0, Billing.SmallBusinessRevenue(2027));
    }
}
