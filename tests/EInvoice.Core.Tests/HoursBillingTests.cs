namespace EInvoice.Core.Tests;

public class HoursBillingTests : StoreTestBase
{
    [Fact]
    public void Several_jobs_share_one_invoice()
    {
        var (shop, app) = SaveTwoJobs();
        SaveHours(shop, 12, 1.5m, "Warenkorb");
        SaveHours(shop, 5, 2);
        SaveHours(app, 20, 4);

        var draft = Hours.CreateDraft(Hours.OpenEntries(), listDays: true);

        Assert.Equal(["App", "Programmierung: Webshop"], draft.Lines.Select(l => l.Name));
        Assert.Equal(382m + 280m, TaxRules.Calculate(draft, TestData.Company()).Net);
        Assert.Equal("05.01.2026, 2 Std.\n12.01.2026, 1,5 Std., Warenkorb", draft.Lines[1].Details);
        Assert.Equal((new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 20)), (draft.ServiceFrom, draft.ServiceTo!.Value));
        Assert.Empty(Hours.OpenEntries());
        Assert.All(Store.TimeEntries(), e => Assert.Equal(e.JobId == shop.Id ? 80m : 95.5m, e.BilledRate));
        Assert.Contains("Warenkorb", PdfText(Billing.Issue(draft).File));
        Assert.Empty(Store.Articles());
    }

    [Fact]
    public void Selected_entries_become_separate_lines()
    {
        var (shop, app) = SaveTwoJobs();
        var entries = new[] { SaveHours(shop, 12, 1.5m, "Warenkorb"), SaveHours(shop, 5, 2), SaveHours(app, 8, 4) };
        var remaining = SaveHours(app, 20, 1);

        var draft = Hours.CreateDraft(entries, listDays: true, linePerEntry: true);

        Assert.Equal(
            [
                ("Programmierung: Webshop", 2m, 80m, "05.01.2026"),
                ("App", 4m, 95.5m, "08.01.2026"),
                ("Programmierung: Webshop", 1.5m, 80m, "12.01.2026, Warenkorb"),
            ],
            draft.Lines.Select(l => (l.Name, l.Quantity, l.UnitPrice, l.Details)));
        Assert.Equal((new DateOnly(2026, 1, 5), (DateOnly?)new DateOnly(2026, 1, 12)), (draft.ServiceFrom, draft.ServiceTo));
        Assert.Equal(remaining.Id, Assert.Single(Hours.OpenEntries()).Id);
    }

    [Fact]
    public void Hours_are_never_billed_twice()
    {
        var (shop, _) = SaveTwoJobs();
        var entry = SaveHours(shop, 5, 2);

        var draft = Hours.CreateDraft([entry], listDays: false);
        Assert.Throws<InvalidOperationException>(() => Hours.CreateDraft([entry], listDays: false));

        Store.Delete(draft);
        Assert.Single(Hours.OpenEntries());

        var invoice = Billing.Issue(Hours.CreateDraft(Hours.OpenEntries(), listDays: false)).Document;
        Assert.Empty(Hours.OpenEntries());

        Billing.Cancel(invoice);
        Assert.Single(Hours.OpenEntries());

        Store.Save(Billing.CopyAs(Store.Document(invoice.Id)!, DocumentKind.Invoice));
        Assert.Empty(Hours.OpenEntries());
    }

    [Fact]
    public void Tax_free_teaching_needs_its_own_invoice()
    {
        var (school, project) = SaveTwoJobs();
        school.TaxFree = true;
        school.Unit = Units.Lesson;
        Store.Save(school);
        var lessons = SaveHours(school, 5, 2);
        SaveHours(project, 6, 1);

        Assert.Throws<InvalidOperationException>(() => Hours.CreateDraft(Hours.OpenEntries(), listDays: true));

        var draft = Hours.CreateDraft([lessons], listDays: true);
        var totals = TaxRules.Calculate(draft, TestData.Company());
        Assert.Equal((160m, 0m), (totals.Net, totals.Tax));
        Assert.Contains("§ 4 Nr. 21", PdfText(Billing.Issue(draft).File));
    }

    [Fact]
    public void A_job_named_after_its_customer_is_not_repeated_on_the_invoice()
    {
        var job = new Job { Name = "Gymnasium Nord", Activity = "Unterricht" };
        Assert.Equal("Unterricht", job.LineName("Gymnasium Nord"));
        Assert.Equal("Unterricht: Gymnasium Nord", job.LineName("Stadt Köln"));
    }

    [Fact]
    public void Jobs_for_the_same_school_are_told_apart_by_their_activity()
    {
        Store.Save(new Job { Name = "Gymnasium Nord", Activity = "Unterricht" });
        Store.Save(new Job { Name = "Gymnasium Nord", Activity = "Förderkurs" });

        Assert.Equal(["Gymnasium Nord, Förderkurs", "Gymnasium Nord, Unterricht"], Store.Jobs().Select(j => j.Label()));
        Assert.Equal("Website", new Job { Name = "Website", Activity = "" }.Label());
        Assert.Equal("Programmierung", new Job { Name = "Programmierung", Activity = "Programmierung" }.Label());
    }

    [Fact]
    public void Tax_free_teaching_of_a_small_business_names_only_the_teaching_exemption()
    {
        Store.Save(TestData.Company(smallBusiness: true));
        var (school, _) = SaveTwoJobs();
        school.TaxFree = true;
        Store.Save(school);
        SaveHours(school, 5, 2);

        var text = PdfText(Billing.Issue(Hours.CreateDraft(Hours.OpenEntries(), listDays: true)).File);

        Assert.Contains("§ 4 Nr. 21", text);
        Assert.DoesNotContain("§ 19", text);
    }

    [Fact]
    public void Small_businesses_also_need_separate_invoices_for_tax_free_teaching()
    {
        Store.Save(TestData.Company(smallBusiness: true));
        var (school, project) = SaveTwoJobs();
        school.TaxFree = true;
        Store.Save(school);
        SaveHours(school, 5, 2);
        SaveHours(project, 6, 1);

        Assert.Throws<InvalidOperationException>(() => Hours.CreateDraft(Hours.OpenEntries(), listDays: true));
    }

    [Fact]
    public void New_jobs_start_tax_free_if_the_company_teaches_tax_free()
    {
        Assert.False(Hours.NewJob().TaxFree);

        SaveTeachingCompany();

        Assert.True(Hours.NewJob().TaxFree);
    }

    [Fact]
    public void Taxable_jobs_stay_taxable_if_the_company_teaches_tax_free()
    {
        SaveTeachingCompany();
        var (project, _) = SaveTwoJobs();
        SaveHours(project, 5, 2);

        Assert.Equal(TaxCase.Normal, Hours.CreateDraft(Hours.OpenEntries(), listDays: true).TaxCase);
    }
}
