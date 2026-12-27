using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

public record JobRow(Job Job, string Customer)
{
    private bool IsNamedAfterCustomer => Customer == Job.Name;
    public string Title => IsNamedAfterCustomer ? Job.Label() : $"{Job.Label()} ({Customer})";
    public string Text => TextFormat.JoinFilled(", ",
        IsNamedAfterCustomer ? "" : Customer,
        Strings.RatePerUnit.With(German.Euro(Job.Rate), Job.Unit),
        Job.Closed ? Strings.JobClosed : "");
    public string EditName => Strings.EditNamed.With(Job.Label());
}

public record HourRow(TimeEntry Entry, Job? Job, BillingDocument? Invoice)
{
    public string Day => $"{Entry.Date.ToString("ddd", CultureInfo.CurrentUICulture)} {Entry.Date:dd.MM.yy}";
    public string JobName => Job?.Name ?? Strings.UnknownJob;
    public string JobLabel => Job?.Label() ?? Strings.UnknownJob;
    public string Text => TextFormat.JoinFilled(", ", Job?.Activity ?? "", Entry.Span, Entry.Note);
    public bool HasText => Text != "";
    public string Quantity => $"{German.Number(Entry.Quantity)} {Job?.Unit}";
    public string Amount => German.Euro(Money.Round(Entry.Quantity * Rate));
    public bool IsOpen => Invoice == null;
    public bool IsBilled => Invoice != null;
    public string InvoiceNumber => Invoice?.Number ?? Strings.StatusDraft;
    public bool IsPicked { get; set; }
    public double PickOpacity => IsOpen ? 1 : 0;
    public string PickName => Strings.PickEntry.With(JobLabel, German.Date(Entry.Date));

    private decimal Rate => (IsBilled ? Entry.BilledRate : null) ?? Job?.Rate ?? 0;
}

public record DueRow(Guid CustomerId, string Name, string Text, string Amount)
{
    public string BillName => Strings.BillAllFor.With(Name);
}

/// <summary>Records hours for jobs and turns them into invoice drafts.</summary>
public partial class HoursView : UserControl
{
    private enum EntryFilter { Open, Billed, All }

    /// <summary>The job used last, so that several days can be entered in quick succession.</summary>
    private static Guid lastJobId;

    private readonly HashSet<Guid> pickedIds = [];
    private Dictionary<Guid, Job> jobs = [];
    private Dictionary<Guid, string> customerNames = [];

    public HoursView()
    {
        InitializeComponent();
        Accessibility.NameFields(EntryForm);
        DateBox.Value = App.Today;
        Filter.ItemsSource = new[] { Strings.StatusOpen, Strings.FilterBilled, Strings.FilterAll };
        Filter.SelectedIndex = (int)EntryFilter.Open;
        Fill();
    }

    private JobRow Row(Job job) => new(job, CustomerName(job.CustomerId));

    private string CustomerName(Guid id) => customerNames.GetValueOrDefault(id, Strings.CustomerMissing);

    private void Fill()
    {
        var allJobs = App.Store.Jobs();
        jobs = allJobs.ToDictionary(j => j.Id);
        customerNames = App.Store.Customers().ToDictionary(c => c.Id, c => c.Name);
        WorkPanel.Show(allJobs.Count > 0);
        WelcomePanel.Show(allJobs.Count == 0);

        var active = allJobs.Where(j => !j.Closed).Select(Row).ToList();
        JobBox.ItemsSource = active;
        JobBox.SelectedItem = active.FirstOrDefault(r => r.Job.Id == lastJobId) ?? active.FirstOrDefault();
        JobList.ItemsSource = allJobs.OrderBy(j => j.Closed).Select(Row).ToList();
        FillDue();
        FillEntries();
    }

    private void FillDue()
    {
        DueList.ItemsSource = App.Hours.OpenEntries()
            .Where(e => jobs.ContainsKey(e.JobId))
            .GroupBy(e => jobs[e.JobId].CustomerId)
            .Select(CreateDueRow)
            .OrderBy(r => r.Name, German.Comparer)
            .ToList();
        NothingDue.Show(DueList.Items.Count == 0);
    }

    private DueRow CreateDueRow(IGrouping<Guid, TimeEntry> customerEntries)
    {
        var customer = CustomerName(customerEntries.Key);
        var perJob = customerEntries
            .GroupBy(e => jobs[e.JobId])
            .OrderBy(g => g.Key.Label(), German.Comparer)
            .Select(g => (Job: g.Key, Quantity: g.Sum(e => e.Quantity)))
            .ToList();
        var lines = perJob.Select(x =>
        {
            var quantity = $"{German.Number(x.Quantity)} {x.Job.Unit}";
            return $"{(x.Job.Name == customer ? x.Job.Activity : x.Job.Label())}: {quantity}";
        });
        return new(customerEntries.Key, customer, string.Join("\n", lines), German.Euro(perJob.Sum(x => Money.Round(x.Quantity * x.Job.Rate))));
    }

    private void FillEntries()
    {
        var filter = (EntryFilter)Filter.SelectedIndex;
        var documents = App.Store.Documents().ToDictionary(d => d.Id);
        List.ItemsSource = App.Store.TimeEntries()
            .Select(e => new HourRow(e, jobs.GetValueOrDefault(e.JobId), HoursBilling.BilledIn(e, documents)) { IsPicked = pickedIds.Contains(e.Id) })
            .Where(r => filter == EntryFilter.All || r.IsOpen == (filter == EntryFilter.Open))
            .ToList();
        Empty.Show(List.Items.Count == 0);
        Empty.Text = filter == EntryFilter.Open ? Strings.NoOpenHours : Strings.NothingHereYet;
        ShowPicked();
    }

    // ---- Recording hours ----

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (jobs.Count > 0)
            FillEntries();
    }

    private void OnJobSelected(object sender, SelectionChangedEventArgs e)
    {
        if (JobBox.SelectedItem is not JobRow row)
        {
            Hint.Text = Strings.AllJobsClosed;
            return;
        }
        lastJobId = row.Job.Id;
        bool lessons = row.Job.Unit == Units.Lesson;
        AmountField.Header = lessons ? Strings.Lessons : Strings.Hours;
        Hint.Text = lessons ? Strings.LessonInputHint : Strings.HourInputHint;
    }

    private void OnEntryKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        e.Handled = true;
        OnAddEntry(sender, e);
    }

    private void OnAddEntry(object sender, RoutedEventArgs e)
    {
        ElementExtensions.CommitFocusedField();
        if (JobBox.SelectedItem is not JobRow row)
        {
            App.Shell.Toast(Strings.ChooseJob);
        }
        else if (DateBox.Value is not { } date)
        {
            App.Shell.Toast(Strings.EnterDate);
        }
        else if (!TimeInput.TryParse(AmountBox.Text, row.Job.Unit, out var quantity, out var span))
        {
            App.Shell.Toast(Strings.TimeNotUnderstood);
            AmountBox.Focus();
        }
        else
        {
            App.Store.Save(new TimeEntry { JobId = row.Job.Id, Date = date, Quantity = quantity, Span = span, Note = NoteBox.Text.Trim() });
            AmountBox.Clear();
            NoteBox.Clear();
            Filter.SelectedIndex = (int)EntryFilter.Open;
            Fill();
            AmountBox.Focus();
        }
    }

    private async void OnEditEntry(object sender, RoutedEventArgs e)
    {
        var entry = sender.Item<HourRow>().Entry;
        var choices = jobs.Values.Where(j => !j.Closed || j.Id == entry.JobId).Select(Row).ToList();
        if (await HoursDialogs.EditEntryAsync(entry, choices))
            Fill();
    }

    private async void OnDeleteEntry(object sender, RoutedEventArgs e)
    {
        var row = sender.Item<HourRow>();
        var summary = $"{row.JobLabel}, {German.Date(row.Entry.Date)}, {row.Quantity}";
        if (!await App.Shell.AskAsync(Strings.DeleteEntryQuestion, summary, Strings.Delete, isDanger: true))
            return;
        App.Store.Delete(row.Entry);
        Fill();
    }

    private void OnOpenInvoice(object sender, RoutedEventArgs e) => App.Shell.Open(sender.Item<HourRow>().Invoice!);

    // ---- Jobs ----

    private async void OnNewJob(object sender, RoutedEventArgs e)
    {
        var job = App.Hours.NewJob();
        if (!await HoursDialogs.EditJobAsync(job, isNew: true))
            return;
        lastJobId = job.Id;
        Fill();
        _ = Dispatcher.BeginInvoke(AmountBox.Focus);
    }

    private async void OnEditJob(object sender, RoutedEventArgs e)
    {
        if (await HoursDialogs.EditJobAsync(sender.Item<JobRow>().Job, isNew: false))
            Fill();
    }

    // ---- Billing ----

    private List<TimeEntry> PickedEntries()
    {
        var open = App.Hours.OpenEntries();
        pickedIds.IntersectWith(open.Select(e => e.Id));
        return [.. open.Where(e => pickedIds.Contains(e.Id))];
    }

    private void ShowPicked()
    {
        var entries = PickedEntries();
        PickedBar.Show(entries.Count > 0);
        // An invoice goes to exactly one customer: say so right here and not only after the click
        bool sameCustomer = entries.Select(e => jobs.GetValueOrDefault(e.JobId)?.CustomerId).Distinct().Count() == 1;
        var total = entries.Sum(e => Money.Round(e.Quantity * (jobs.GetValueOrDefault(e.JobId)?.Rate ?? 0)));
        PickedText.Text = sameCustomer ? Strings.EntriesPicked.With(entries.Count, German.Euro(total)) : Strings.PickOneCustomer;
        BillPickedButton.IsEnabled = sameCustomer;
    }

    private void OnPick(object sender, RoutedEventArgs e)
    {
        var id = sender.Item<HourRow>().Entry.Id;
        if (((CheckBox)sender).IsChecked == true)
            pickedIds.Add(id);
        else
            pickedIds.Remove(id);
        ShowPicked();
    }

    private void OnClearPicked(object sender, RoutedEventArgs e)
    {
        pickedIds.Clear();
        FillEntries();
    }

    private void OnBillPicked(object sender, RoutedEventArgs e) =>
        App.Shell.Edit(App.Hours.CreateDraft(PickedEntries(), listDays: true, linePerEntry: true));

    private async void OnBillCustomer(object sender, RoutedEventArgs e)
    {
        var row = sender.Item<DueRow>();
        var customerJobs = jobs.Values.Where(j => j.CustomerId == row.CustomerId).ToDictionary(j => j.Id);
        if (await HoursDialogs.BillCustomerAsync(row.Name, customerJobs) is { } draft)
            App.Shell.Edit(draft);
    }
}
