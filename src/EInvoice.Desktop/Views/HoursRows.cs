using System.Globalization;
using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

/// <summary>A job in a selection list.</summary>
public record JobRow(Job Job, string Customer)
{
    public string Title => Customer == Job.Name ? Job.Label() : $"{Job.Label()} ({Customer})";
}

/// <summary>A folder in the hours view: a job, a customer with all jobs, or all hours if there is neither.</summary>
/// <param name="Quantity">The open hours as text, empty if there are none.</param>
public record FolderRow(Guid? CustomerId, Job? Job, string Name, string Text, string Quantity, string Amount)
{
    private const double ClosedOpacity = 0.55;

    public bool IsJob => Job != null;
    public bool IsCustomer => CustomerId != null && Job == null;
    public bool HasOpenHours => Quantity != "";
    public string Icon => IsJob ? "\uE8A5" : IsCustomer ? "\uE8B7" : "\uE8FD";
    public double Opacity => Job is { Closed: true } ? ClosedOpacity : 1;

    /// <summary>What screen readers announce.</summary>
    public override string ToString() => TextFormat.JoinFilled(", ", Name, Text, Amount);

    /// <summary>All hours, followed by each customer with its jobs.</summary>
    /// <param name="withClosed">Includes closed jobs even if none of their hours are open.</param>
    public static List<FolderRow> CreateAll(
        IEnumerable<Job> jobs, IReadOnlyDictionary<Guid, string> customerNames, IEnumerable<TimeEntry> openEntries, bool withClosed)
    {
        var open = openEntries.ToLookup(e => e.JobId);
        var visible = jobs.Where(j => withClosed || !j.Closed || open.Contains(j.Id)).ToList();
        var customers = visible
            .GroupBy(j => j.CustomerId)
            .Select(g => (Id: g.Key, Name: customerNames.GetValueOrDefault(g.Key, Strings.CustomerMissing), Jobs: g.ToList()))
            .OrderBy(c => c.Name, German.Comparer);

        var rows = new List<FolderRow> { new(null, null, Strings.AllHours, Strings.OfAllCustomers, OpenQuantity(visible, open), OpenAmount(visible, open)) };
        foreach (var (id, name, customerJobs) in customers)
        {
            var quantity = OpenQuantity(customerJobs, open);
            var count = customerJobs.Count == 1 ? Strings.OneJob : Strings.JobCount.With(customerJobs.Count);
            var text = TextFormat.JoinFilled(", ", count, quantity == "" ? Strings.NothingOpen : Strings.QuantityOpen.With(quantity));
            rows.Add(new(id, null, name, text, quantity, OpenAmount(customerJobs, open)));
            rows.AddRange(customerJobs
                .OrderBy(j => j.Closed)
                .Select(j => new FolderRow(id, j, j.Name, Describe(j), OpenQuantity([j], open), OpenAmount([j], open))));
        }
        return rows;
    }

    private static string Describe(Job job) => TextFormat.JoinFilled(", ",
        job.Activity,
        Strings.RatePerUnit.With(German.Euro(job.Rate), job.Unit),
        job.Closed ? Strings.JobClosed : "");

    /// <summary>Hours and lessons differ in length and are therefore not added up.</summary>
    private static string OpenQuantity(IEnumerable<Job> jobs, ILookup<Guid, TimeEntry> open) => string.Join(" + ", jobs
        .Where(j => open.Contains(j.Id))
        .GroupBy(j => j.Unit)
        .Select(g => $"{German.Number(g.Sum(j => open[j.Id].Sum(e => e.Quantity)))} {g.Key}"));

    private static string OpenAmount(IEnumerable<Job> jobs, ILookup<Guid, TimeEntry> open)
    {
        var billable = jobs.Where(j => open.Contains(j.Id)).ToList();
        return billable.Count == 0 ? "" : German.Euro(billable.Sum(j => Money.Round(open[j.Id].Sum(e => e.Quantity) * j.Rate)));
    }
}

/// <summary>Heading above the entries of a month.</summary>
public record MonthRow(string Name, string Total);

public record HourRow(TimeEntry Entry, Job? Job, BillingDocument? Invoice)
{
    /// <summary>The entry is listed below its job, which therefore does not have to be repeated.</summary>
    public bool InJob { get; init; }
    /// <summary>Only set where entries of several customers are listed.</summary>
    public string Customer { get; init; } = "";
    public MonthRow? Month { get; private set; }

    public string Day => $"{Entry.Date.ToString("ddd", CultureInfo.CurrentUICulture)} {Entry.Date:dd.MM.yy}";
    public string JobLabel => Job?.Label() ?? Strings.UnknownJob;
    public string Title => InJob ? TextFormat.JoinFilled(", ", Entry.Span, Entry.Note) : Job?.Name ?? Strings.UnknownJob;
    public string Text => InJob ? "" : TextFormat.JoinFilled(", ", Customer == Job?.Name ? "" : Customer, Job?.Activity ?? "", Entry.Span, Entry.Note);
    public bool HasText => Text != "";
    public string Quantity => $"{German.Number(Entry.Quantity)} {Job?.Unit}";
    public string Amount => German.Euro(Total);
    public bool IsOpen => Invoice == null;
    public bool IsBilled => Invoice != null;
    public string InvoiceNumber => Invoice?.Number ?? Strings.StatusDraft;
    public bool IsPicked { get; set; }
    public double PickOpacity => IsOpen ? 1 : 0;
    public string PickName => Strings.PickEntry.With(JobLabel, German.Date(Entry.Date));

    private decimal Rate => (IsBilled ? Entry.BilledRate : null) ?? Job?.Rate ?? 0;
    private decimal Total => Money.Round(Entry.Quantity * Rate);

    /// <summary>Gives every row the heading of its month with the total of the given rows.</summary>
    public static void AssignMonths(IEnumerable<HourRow> rows)
    {
        foreach (var month in rows.GroupBy(r => (r.Entry.Date.Year, r.Entry.Date.Month)))
        {
            var name = month.First().Entry.Date.ToString("MMMM yyyy", CultureInfo.CurrentUICulture);
            var heading = new MonthRow(name, German.Euro(month.Sum(r => r.Total)));
            foreach (var row in month)
                row.Month = heading;
        }
    }
}
