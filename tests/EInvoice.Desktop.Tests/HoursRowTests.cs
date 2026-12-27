using EInvoice.Core;
using EInvoice.Desktop.Resources;
using EInvoice.Desktop.Views;

namespace EInvoice.Desktop.Tests;

public class HoursRowTests
{
    private readonly Job job = new() { Name = "Gymnasium Nord", Activity = "Förderkurs", Rate = 40 };

    [Fact]
    public void The_job_selection_shows_the_activity()
    {
        Assert.Equal("Gymnasium Nord, Förderkurs (Stadt Köln)", new JobRow(job, "Stadt Köln").Title);
        Assert.Equal("Gymnasium Nord, Förderkurs", new JobRow(job, "Gymnasium Nord").Title);
    }

    [Fact]
    public void An_entry_shows_the_activity_before_time_and_note()
    {
        var entry = new TimeEntry { Span = "8:00–9:30", Note = "Klasse 7" };

        Assert.Equal("Förderkurs, 8:00–9:30, Klasse 7", new HourRow(entry, job, null).Text);
        Assert.Equal("Stadt Köln, Förderkurs, 8:00–9:30, Klasse 7", new HourRow(entry, job, null) { Customer = "Stadt Köln" }.Text);
        Assert.False(new HourRow(new TimeEntry(), null, null).HasText);
    }

    [Fact]
    public void An_entry_below_its_job_does_not_repeat_the_job()
    {
        var row = new HourRow(new TimeEntry { Span = "8:00–9:30", Note = "Klasse 7" }, job, null) { InJob = true };

        Assert.Equal("8:00–9:30, Klasse 7", row.Title);
        Assert.False(row.HasText);
    }

    [Fact]
    public void Entries_are_totalled_per_month_with_the_billed_rate()
    {
        HourRow[] rows =
        [
            new(new TimeEntry { Date = new(2026, 12, 20), Quantity = 2 }, job, null),
            new(new TimeEntry { Date = new(2026, 12, 1), Quantity = 1, BilledRate = 30 }, job, new BillingDocument()),
            new(new TimeEntry { Date = new(2025, 12, 1), Quantity = 1 }, job, null),
        ];

        HourRow.AssignMonths(rows);

        Assert.Equal(German.Euro(110), rows[0].Month!.Total);
        Assert.Equal(rows[0].Month, rows[1].Month);
        Assert.Equal(German.Euro(40), rows[2].Month!.Total);
        Assert.NotEqual(rows[0].Month, rows[2].Month);
    }

    [Fact]
    public void Folders_list_each_customer_with_its_jobs_and_open_hours()
    {
        var shop = new Job { CustomerId = Guid.NewGuid(), Name = "Shop", Activity = "Programmierung", Rate = 80 };
        var course = new Job { CustomerId = shop.CustomerId, Name = "Kurs", Activity = "Unterricht", Rate = 35, Unit = Units.Lesson };
        var site = new Job { CustomerId = Guid.NewGuid(), Name = "Website", Rate = 75 };
        var names = new Dictionary<Guid, string> { [shop.CustomerId] = "Zweirad", [site.CustomerId] = "Café" };
        TimeEntry[] open = [new() { JobId = shop.Id, Quantity = 1.5m }, new() { JobId = shop.Id, Quantity = 2 }, new() { JobId = course.Id, Quantity = 2 }];

        var rows = FolderRow.CreateAll([shop, course, site], names, open, withClosed: false);

        Assert.Equal([Strings.AllHours, "Café", "Website", "Zweirad", "Shop", "Kurs"], rows.Select(r => r.Name));
        Assert.Equal([German.Euro(350), "", "", German.Euro(350), German.Euro(280), German.Euro(70)], rows.Select(r => r.Amount));
        Assert.Equal($"3,5 {Units.Hour} + 2 {Units.Lesson}", rows[3].Quantity);
        Assert.StartsWith(Strings.JobCount.With(2), rows[3].Text);
        Assert.Equal($"{Strings.OneJob}, {Strings.NothingOpen}", rows[1].Text);
        Assert.Equal($"Programmierung, {Strings.RatePerUnit.With(German.Euro(80), Units.Hour)}", rows[4].Text);
        Assert.True(rows[3].IsCustomer);
        Assert.True(rows[4].IsJob);
    }

    [Fact]
    public void Closed_jobs_only_show_up_on_request_or_with_open_hours()
    {
        job.Closed = true;
        TimeEntry[] open = [new() { JobId = job.Id, Quantity = 1 }];

        Assert.Single(FolderRow.CreateAll([job], new Dictionary<Guid, string>(), [], withClosed: false));
        Assert.Equal(3, FolderRow.CreateAll([job], new Dictionary<Guid, string>(), [], withClosed: true).Count);
        Assert.Equal(3, FolderRow.CreateAll([job], new Dictionary<Guid, string>(), open, withClosed: false).Count);
    }

    [Fact]
    public void Jobs_of_a_deleted_customer_stay_reachable()
    {
        var rows = FolderRow.CreateAll([job], new Dictionary<Guid, string>(), [], withClosed: false);

        Assert.Equal([Strings.AllHours, Strings.CustomerMissing, job.Name], rows.Select(r => r.Name));
    }

    [Fact]
    public void Hours_of_an_unknown_job_do_not_break_the_folders()
    {
        var rows = FolderRow.CreateAll([job], new Dictionary<Guid, string>(), [new() { JobId = Guid.NewGuid(), Quantity = 1 }], withClosed: false);

        Assert.All(rows, r => Assert.False(r.HasOpenHours));
    }
}
