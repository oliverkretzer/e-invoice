using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>Turns tracked hours into invoice drafts and keeps hours from being billed twice.</summary>
public class HoursBilling(Store store, BillingService billing)
{
    /// <summary>The invoice or draft containing the hours. Null means they still have to be billed.</summary>
    public static BillingDocument? BilledIn(TimeEntry entry, IReadOnlyDictionary<Guid, BillingDocument> documents) =>
        entry.DocId is { } id && documents.TryGetValue(id, out var document) && document.Status != DocumentStatus.Cancelled ? document : null;

    /// <summary>A job with the defaults of the company. It is not saved yet.</summary>
    public Job NewJob() => new() { TaxFree = billing.Company.TaxFreeTeaching };

    public List<TimeEntry> OpenEntries()
    {
        var documents = store.Documents().ToDictionary(d => d.Id);
        return [.. store.TimeEntries().Where(e => BilledIn(e, documents) == null)];
    }

    /// <summary>Creates one draft for one customer.</summary>
    /// <param name="entries">Open entries whose jobs all belong to the same customer.</param>
    /// <param name="listDays">Lists the individual days below each job. Only relevant for one line per job.</param>
    /// <param name="linePerEntry">Creates a line for every entry instead of one line per job.</param>
    public BillingDocument CreateDraft(IReadOnlyCollection<TimeEntry> entries, bool listDays, bool linePerEntry = false)
    {
        if (entries.Count == 0)
            throw new InvalidOperationException(Messages.NoHoursSelected);
        var open = OpenEntries().Select(e => e.Id).ToHashSet();
        if (entries.Any(e => !open.Contains(e.Id)))
            throw new InvalidOperationException(Messages.HoursAlreadyBilled);
        var jobs = store.Jobs().Where(j => entries.Any(e => e.JobId == j.Id)).ToList();
        if (jobs.Select(j => j.CustomerId).Distinct().Count() != 1)
            throw new InvalidOperationException(Messages.HoursNeedOneCustomer);
        if (jobs.Select(j => j.TaxFree).Distinct().Count() > 1)
            throw new InvalidOperationException(Messages.HoursMixTaxCases);

        var draft = billing.New(DocumentKind.Invoice);
        draft.Buyer = store.Customers().FirstOrDefault(c => c.Id == jobs[0].CustomerId)
            ?? throw new InvalidOperationException(Messages.JobCustomerDeleted);
        // The jobs decide, not the default of the company
        draft.TaxCase = jobs[0].TaxFree ? TaxCase.Education : TaxCase.Normal;
        draft.ServiceFrom = entries.Min(e => e.Date);
        var lastDay = entries.Max(e => e.Date);
        draft.ServiceTo = lastDay == draft.ServiceFrom ? null : lastDay;

        var sorted = entries.OrderBy(e => e.Date).ThenBy(e => e.Span, StringComparer.Ordinal).ToList();
        var lines = linePerEntry
            ? sorted.Select(e => EntryLine(e, jobs.First(j => j.Id == e.JobId), draft.Buyer))
            : jobs.Select(j => JobLine(j, [.. sorted.Where(e => e.JobId == j.Id)], draft.Buyer, listDays));
        foreach (var line in lines)
            draft.Lines.Add(line);

        store.InTransaction(() =>
        {
            store.Save(draft);
            foreach (var entry in entries)
            {
                entry.DocId = draft.Id;
                entry.BilledRate = jobs.First(j => j.Id == entry.JobId).Rate;
                store.Save(entry);
            }
        });
        return draft;
    }

    private static DocumentLine EntryLine(TimeEntry entry, Job job, Customer buyer) => new()
    {
        Name = job.LineName(buyer.Name),
        Unit = job.Unit,
        UnitPrice = job.Rate,
        Quantity = entry.Quantity,
        Details = TextFormat.JoinFilled(", ", German.Date(entry.Date), entry.Span, entry.Note),
    };

    private static DocumentLine JobLine(Job job, List<TimeEntry> entries, Customer buyer, bool listDays) => new()
    {
        Name = job.LineName(buyer.Name),
        Unit = job.Unit,
        UnitPrice = job.Rate,
        Quantity = entries.Sum(e => e.Quantity),
        Details = !listDays ? "" : string.Join("\n", entries.Select(e =>
            TextFormat.JoinFilled(", ", German.Date(e.Date), e.Span, $"{German.Number(e.Quantity)} {job.Unit}", e.Note))),
    };
}
