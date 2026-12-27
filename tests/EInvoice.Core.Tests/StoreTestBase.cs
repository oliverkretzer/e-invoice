using UglyToad.PdfPig;

namespace EInvoice.Core.Tests;

/// <summary>Gives every test its own database and a fixed date.</summary>
public abstract class StoreTestBase : IDisposable
{
    protected StoreTestBase()
    {
        Store = new Store(Path.Combine(TempDirectory, "invoices.db"));
        Store.Save(TestData.Company());
        Billing = new BillingService(Store, () => Today);
        Hours = new HoursBilling(Store, Billing);
    }

    protected string TempDirectory { get; } = Directory.CreateTempSubdirectory("einvoice-test-").FullName;
    protected Store Store { get; }
    protected BillingService Billing { get; }
    protected HoursBilling Hours { get; }
    protected DateOnly Today { get; set; } = new(2026, 12, 27);

    public void Dispose()
    {
        Store.Dispose();
        Directory.Delete(TempDirectory, recursive: true);
        GC.SuppressFinalize(this);
    }

    protected BillingDocument Draft(OutputFormat format = OutputFormat.Zugferd)
    {
        var draft = Billing.New(DocumentKind.Invoice);
        draft.Buyer = TestData.Buyer();
        draft.Format = format;
        draft.Title = "Umbau Backstube";
        TestData.AddSampleLines(draft);
        return draft;
    }

    /// <summary>A small business whose teaching is usually exempt under § 4 No. 21 UStG.</summary>
    protected void SaveTeachingCompany()
    {
        var company = TestData.Company(smallBusiness: true);
        company.TaxFreeTeaching = true;
        Store.Save(company);
    }

    protected (Job Shop, Job App) SaveTwoJobs()
    {
        var customer = TestData.Buyer();
        Store.Save(customer);
        var shop = new Job { Name = "Webshop", Activity = "Programmierung", CustomerId = customer.Id, Rate = 80 };
        var app = new Job { Name = "App", CustomerId = customer.Id, Rate = 95.5m };
        Store.Save(shop);
        Store.Save(app);
        return (shop, app);
    }

    /// <summary>Saves hours worked on the given day in January 2026.</summary>
    protected TimeEntry SaveHours(Job job, int day, decimal quantity, string note = "")
    {
        var entry = new TimeEntry { JobId = job.Id, Date = new DateOnly(2026, 1, day), Quantity = quantity, Note = note };
        Store.Save(entry);
        return entry;
    }

    protected static string PdfText(ExportFile file) => PdfText(file.Data);

    protected static string PdfText(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return string.Join("\n", document.GetPages().Select(page => string.Join(" ", page.GetWords())));
    }
}
