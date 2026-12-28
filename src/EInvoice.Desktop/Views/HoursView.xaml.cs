using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

/// <summary>Records hours in folders by customer and job, and turns them into invoice drafts.</summary>
public partial class HoursView : UserControl
{
    private enum EntryFilter { Open, Billed, All }

    /// <summary>The job used last, so that hours can be recorded right away when coming back.</summary>
    private static Guid lastJobId;

    private readonly HashSet<Guid> pickedIds = [];
    private Dictionary<Guid, Job> jobs = [];
    private Dictionary<Guid, string> customerNames = [];
    /// <summary>Null until the first folder has been selected.</summary>
    private FolderRow? folder;
    private bool isFilling;

    public HoursView()
    {
        InitializeComponent();
        Accessibility.NameFields(EntryForm);
        DateBox.Value = App.Today;
        Filter.ItemsSource = new[] { Strings.StatusOpen, Strings.FilterBilled, Strings.FilterAll };
        Filter.SelectedIndex = (int)EntryFilter.Open;
        Fill();
    }

    private EntryFilter SelectedFilter => (EntryFilter)Filter.SelectedIndex;

    private string CustomerName(Guid id) => customerNames.GetValueOrDefault(id, Strings.CustomerMissing);

    private void Fill()
    {
        jobs = App.Store.Jobs().ToDictionary(j => j.Id);
        customerNames = App.Store.Customers().ToDictionary(c => c.Id, c => c.Name);
        WorkPanel.Show(jobs.Count > 0);
        Filter.Show(jobs.Count > 0);
        WelcomePanel.Show(jobs.Count == 0);
        FillFolders();
    }

    private void FillFolders()
    {
        var rows = FolderRow.CreateAll(jobs.Values, customerNames, App.Hours.OpenEntries(), withClosed: SelectedFilter != EntryFilter.Open);
        isFilling = true;
        Folders.ItemsSource = Grouped(rows, nameof(FolderRow.CustomerId));
        Folders.SelectedItem = folder == null ? FirstFolder(rows) : SameFolder(rows, folder);
        isFilling = false;
        ShowFolder();
    }

    private static FolderRow FirstFolder(List<FolderRow> rows) =>
        rows.Find(r => r.Job?.Id == lastJobId && r.IsJob) ?? rows.Find(r => r.Job is { Closed: false }) ?? rows[0];

    /// <summary>A job that is no longer listed gives way to its customer.</summary>
    private static FolderRow SameFolder(List<FolderRow> rows, FolderRow previous) =>
        rows.Find(r => r.IsJob && r.Job!.Id == previous.Job?.Id) ?? rows.Find(r => !r.IsJob && r.CustomerId == previous.CustomerId) ?? rows[0];

    private static ListCollectionView Grouped<T>(List<T> rows, string property)
    {
        var view = new ListCollectionView(rows);
        view.GroupDescriptions.Add(new PropertyGroupDescription(property));
        return view;
    }

    // ---- Folders ----

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (jobs.Count > 0)
            FillFolders();
    }

    private void OnFolderSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!isFilling)
            ShowFolder();
    }

    private void ShowFolder()
    {
        // Ctrl+click clears the selection, but the folder is still the one shown
        if (Folders.SelectedItem is FolderRow selected)
            folder = selected;
        if (folder == null)
            return;

        var customer = folder.CustomerId is { } customerId ? CustomerName(customerId) : "";
        FolderTitle.Text = folder.Name;
        FolderText.Text = folder.IsJob ? TextFormat.JoinFilled(", ", customer == folder.Name ? "" : customer, folder.Text)
            : folder.IsCustomer ? Strings.AllOfCustomer
            : folder.Text;
        FolderAmount.Text = folder.Amount;
        FolderQuantity.Text = folder.HasOpenHours ? Strings.QuantityOpen.With(folder.Quantity) : Strings.NothingOpen;
        EditJobButton.Show(folder.IsJob);
        BillButton.Show(folder.CustomerId != null && folder.HasOpenHours);
        var billLabel = folder.IsCustomer ? Strings.BillAll : Strings.Bill;
        BillButton.Content = billLabel;
        AutomationProperties.SetName(BillButton, $"{billLabel}: {folder.Name}");

        EntryForm.Show(folder.Job is { Closed: false });
        if (folder.Job is { } job)
        {
            lastJobId = job.Id;
            bool lessons = job.Unit == Units.Lesson;
            var label = lessons ? Strings.Lessons : Strings.Hours;
            AmountField.Header = label;
            AutomationProperties.SetName(AmountBox, label);
            Hint.Text = lessons ? Strings.LessonInputHint : Strings.HourInputHint;
        }
        FillEntries();
    }

    private void FillEntries()
    {
        if (folder == null)
            return;
        var documents = App.Store.Documents().ToDictionary(d => d.Id);
        var rows = App.Store.TimeEntries()
            .Where(IsInFolder)
            .Select(e => CreateRow(e, documents))
            .Where(r => SelectedFilter == EntryFilter.All || r.IsOpen == (SelectedFilter == EntryFilter.Open))
            .ToList();
        HourRow.AssignMonths(rows);
        List.ItemsSource = Grouped(rows, nameof(HourRow.Month));
        Empty.Show(rows.Count == 0);
        PickHint.Show(rows.Any(r => r.IsOpen));
        Empty.Text = SelectedFilter != EntryFilter.Open ? Strings.NothingHereYet
            : folder.Job is { Closed: false } ? Strings.NoOpenHours
            : Strings.NoOpenHoursHere;
        ShowPicked();
    }

    private bool IsInFolder(TimeEntry entry) =>
        folder!.Job is { } job ? entry.JobId == job.Id
        : folder.CustomerId == null || jobs.GetValueOrDefault(entry.JobId)?.CustomerId == folder.CustomerId;

    private HourRow CreateRow(TimeEntry entry, Dictionary<Guid, BillingDocument> documents)
    {
        var job = jobs.GetValueOrDefault(entry.JobId);
        return new(entry, job, HoursBilling.BilledIn(entry, documents))
        {
            InJob = folder!.IsJob,
            Customer = folder.CustomerId == null && job != null ? CustomerName(job.CustomerId) : "",
            IsPicked = pickedIds.Contains(entry.Id),
        };
    }

    // ---- Recording hours ----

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
        if (folder?.Job is not { Closed: false } job)
            return;
        if (DateBox.Value is not { } date)
        {
            App.Shell.Toast(Strings.EnterDate);
        }
        else if (!TimeInput.TryParse(AmountBox.Text, job.Unit, out var quantity, out var span))
        {
            App.Shell.Toast(Strings.TimeNotUnderstood);
            AmountBox.Focus();
        }
        else
        {
            App.Store.Save(new TimeEntry { JobId = job.Id, Date = date, Quantity = quantity, Span = span, Note = NoteBox.Text.Trim() });
            AmountBox.Clear();
            NoteBox.Clear();
            // The new entry has to be visible
            if (SelectedFilter == EntryFilter.Billed)
                Filter.SelectedIndex = (int)EntryFilter.Open;
            else
                Fill();
            AmountBox.Focus();
        }
    }

    private async void OnEditEntry(object sender, RoutedEventArgs e)
    {
        var entry = sender.Item<HourRow>().Entry;
        var choices = jobs.Values
            .Where(j => !j.Closed || j.Id == entry.JobId)
            .Select(j => new JobRow(j, CustomerName(j.CustomerId)))
            .ToList();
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

    private void OnNewJob(object sender, RoutedEventArgs e) => AddJob(customerId: null);

    private void OnNewJobForCustomer(object sender, RoutedEventArgs e) => AddJob((Guid?)sender.Item<CollectionViewGroup>().Name);

    private async void AddJob(Guid? customerId)
    {
        var job = App.Hours.NewJob();
        job.CustomerId = customerId ?? Guid.Empty;
        if (!await HoursDialogs.EditJobAsync(job, isNew: true))
            return;
        lastJobId = job.Id;
        folder = null;
        Fill();
        _ = Dispatcher.BeginInvoke(AmountBox.Focus);
    }

    private async void OnEditJob(object sender, RoutedEventArgs e)
    {
        if (folder?.Job is { } job && await HoursDialogs.EditJobAsync(job, isNew: false))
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

    private async void OnBillFolder(object sender, RoutedEventArgs e)
    {
        if (folder?.CustomerId is not { } customerId)
            return;
        var customerJobs = jobs.Values.Where(j => j.CustomerId == customerId).ToDictionary(j => j.Id);
        if (await HoursDialogs.BillCustomerAsync(CustomerName(customerId), customerJobs, folder.Job?.Id) is { } draft)
            App.Shell.Edit(draft);
    }
}
