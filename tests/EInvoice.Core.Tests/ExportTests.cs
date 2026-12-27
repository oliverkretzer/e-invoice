using EInvoice.Core.Resources;

namespace EInvoice.Core.Tests;

public class ExportTests : StoreTestBase
{
    [Fact]
    public void Small_business_invoices_show_the_note_but_no_VAT()
    {
        Store.Save(TestData.Company(smallBusiness: true));
        var (invoice, file) = Billing.Issue(Draft(OutputFormat.Pdf));
        var text = PdfText(file);
        Assert.Contains("§ 19 UStG", text);
        Assert.DoesNotContain("Umsatzsteuer 19", text);
        Assert.DoesNotContain("USt.", text);

        // Switching to regular taxation later does not change the old invoice
        Store.Save(TestData.Company());
        Assert.Contains("§ 19 UStG", PdfText(Billing.Export(Store.Document(invoice.Id)!, OutputFormat.Zugferd)));
    }

    [Fact]
    public void The_tagline_is_not_part_of_the_account_holder()
    {
        var company = TestData.Company();
        company.Tagline = "Softwareentwicklung & IT Beratung";
        var text = PdfText(PdfRenderer.Render(Draft(), company));
        Assert.Contains(company.Tagline, text);
        Assert.Contains($"{company.Name}, IBAN", text);
    }

    [Fact]
    public void Reads_the_size_of_a_PNG() => Assert.Equal(new ImageInfo(true, 1, 1), ImageInfo.Read(TestData.Company().Logo!));

    /// <summary>
    /// Exports every kind of document in every format. If EINVOICE_SAMPLES is set, the files are kept there
    /// so that the official validators can check them, see tools/validate.sh.
    /// </summary>
    [Fact]
    public void Exports_all_kinds_of_documents()
    {
        var directory = Environment.GetEnvironmentVariable("EINVOICE_SAMPLES") ?? TempDirectory;
        void Export(string name, BillingDocument document)
        {
            foreach (var format in Enum.GetValues<OutputFormat>())
            {
                var suffix = format switch
                {
                    OutputFormat.XRechnung => ".xml",
                    OutputFormat.Zugferd => "-zugferd.pdf",
                    OutputFormat.Word => ".docx",
                    _ => ".pdf",
                };
                var file = Billing.Export(document, format);
                Assert.NotEmpty(file.Data);
                File.WriteAllBytes(Path.Combine(directory, name + suffix), file.Data);
            }
        }
        BillingDocument Issue(Action<BillingDocument> change)
        {
            var draft = Draft();
            change(draft);
            return Billing.Issue(draft).Document;
        }

        var standard = Issue(_ => { });
        Export("standard", standard);
        Export("public-authority", Issue(d =>
        {
            d.Buyer.BuyerReference = "04011000-12345-03";
            d.OrderNumber = "PO-4711";
            d.Buyer.Email = "";
            d.ServiceTo = d.ServiceFrom.AddDays(3);
        }));
        Export("cancellation", Billing.Cancel(standard).Cancellation);
        Export("reverse-charge", Issue(d =>
        {
            d.TaxCase = TaxCase.ReverseCharge;
            d.Buyer.VatId = "DE987654321";
        }));
        Export("intra-community", Issue(d =>
        {
            d.TaxCase = TaxCase.IntraCommunity;
            d.Buyer.CountryCode = "AT";
            d.Buyer.VatId = "ATU12345678";
        }));
        Export("third-country", Issue(d =>
        {
            d.TaxCase = TaxCase.ThirdCountryService;
            d.Buyer.CountryCode = "CH";
            d.Buyer.VatId = "CHE123456789";
        }));
        Export("zero-rate", Issue(d =>
        {
            foreach (var line in d.Lines)
                line.VatRate = 0;
        }));

        var (school, _) = SaveTwoJobs();
        school.TaxFree = true;
        school.Unit = Units.Lesson;
        Store.Save(school);
        SaveHours(school, 5, 2, "Vertretung 7b");
        SaveHours(school, 7, 1.5m);
        Export("teaching", Billing.Issue(Hours.CreateDraft(Hours.OpenEntries(), listDays: true)).Document);

        Store.Save(TestData.Company(smallBusiness: true));
        Export("small-business", Issue(_ => { }));

        File.WriteAllBytes(Path.Combine(directory, GermanTexts.ExcelFileName.With(2026)), ExcelExporter.Export(Store.Documents(), TestData.Company(), 2026));
        File.WriteAllBytes(Path.Combine(directory, "preview.png"), PdfRenderer.PreviewPages(standard, standard.Seller!)[0]);
    }

    [Fact]
    public void The_Excel_export_names_the_teaching_exemption_of_a_small_business()
    {
        Store.Save(TestData.Company(smallBusiness: true));
        var draft = Draft();
        draft.TaxCase = TaxCase.Education;
        draft.Number = "RE-1";

        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(ExcelExporter.Export([draft], Billing.Company, 2026)));
        var texts = workbook.Worksheets.SelectMany(sheet => sheet.CellsUsed()).Select(cell => cell.GetString()).ToList();

        Assert.Contains(GermanTexts.ExcelTaxEducation, texts);
        Assert.DoesNotContain(GermanTexts.ExcelTaxSmallBusiness, texts);
    }

    [Fact]
    public void The_order_number_appears_on_the_invoice_but_not_with_the_customer()
    {
        var draft = Draft(OutputFormat.Pdf);
        draft.OrderNumber = "PO-4711";
        draft.Buyer.BuyerReference = "04011000-12345-03";
        var (invoice, file) = Billing.Issue(draft);

        Assert.Contains("PO-4711", PdfText(file));
        var xml = System.Text.Encoding.UTF8.GetString(Billing.Export(invoice, OutputFormat.XRechnung).Data);
        Assert.Matches(@"BuyerOrderReferencedDocument>\s*<ram:IssuerAssignedID>PO-4711<", xml);
        Assert.Contains("BuyerReference>04011000-12345-03<", xml);
        Assert.Equal("04011000-12345-03", Store.Customers().Single().BuyerReference);
    }

    [Fact]
    public void A_corrected_invoice_keeps_the_order_number()
    {
        var draft = Draft();
        draft.OrderNumber = "PO-4711";

        Assert.Equal("PO-4711", Billing.Correct(Billing.Issue(draft).Document).Draft.OrderNumber);
    }
}
