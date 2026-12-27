using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using EInvoice.Core;
using EInvoice.Desktop.Controls;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

/// <summary>Dialogs for time entries, jobs and billing. They stay open until the input is valid or the user cancels.</summary>
internal static class HoursDialogs
{
    /// <returns>True if the entry was changed and saved.</returns>
    public static async Task<bool> EditEntryAsync(TimeEntry entry, List<JobRow> jobs)
    {
        var jobBox = new ComboBox { ItemsSource = jobs, DisplayMemberPath = nameof(JobRow.Title), SelectedItem = jobs.FirstOrDefault(r => r.Job.Id == entry.JobId) };
        var dateBox = new DateBox { Value = entry.Date };
        var timeBox = new TextBox { Text = entry.Span != "" ? entry.Span : German.Number(entry.Quantity) };
        var noteBox = new TextBox { Text = entry.Note };
        var form = new DialogForm()
            .Add(Strings.SchoolOrProject, jobBox)
            .Add(Strings.Date, dateBox)
            .Add(Strings.TimeLabel, timeBox)
            .Add(Strings.NoteOptional, noteBox);

        while (await App.Shell.AskAsync(Strings.EditEntry, form, Strings.Save))
        {
            if (jobBox.SelectedItem is not JobRow row)
            {
                form.Error = Strings.ChooseJob;
            }
            else if (dateBox.Value is not { } date)
            {
                form.Error = Strings.EnterDate;
            }
            else if (!TimeInput.TryParse(timeBox.Text, row.Job.Unit, out var quantity, out var span))
            {
                form.Error = Strings.TimeNotUnderstood;
            }
            else
            {
                entry.JobId = row.Job.Id;
                entry.Date = date;
                entry.Quantity = quantity;
                entry.Span = span;
                entry.Note = noteBox.Text.Trim();
                App.Store.Save(entry);
                return true;
            }
        }
        return false;
    }

    /// <returns>True if the job was saved.</returns>
    public static async Task<bool> EditJobAsync(Job job, bool isNew)
    {
        var form = new JobForm(job, isNew);
        while (await App.Shell.AskAsync(isNew ? Strings.NewJob : Strings.EditJob, form, Strings.Save))
        {
            if (form.TrySave())
                return true;
        }
        return false;
    }

    /// <summary>Lets the user choose period and jobs.</summary>
    /// <param name="onlyJobId">The only job that is ticked at first; null ticks all.</param>
    /// <returns>The new draft, or null if the user cancelled.</returns>
    public static async Task<BillingDocument?> BillCustomerAsync(string customerName, Dictionary<Guid, Job> jobs, Guid? onlyJobId)
    {
        var open = App.Hours.OpenEntries().Where(e => jobs.ContainsKey(e.JobId)).ToList();
        var months = open.Select(e => MonthOf(e.Date)).Distinct().OrderDescending().ToList();
        var periodBox = new ComboBox
        {
            ItemsSource = months.Select(m => m.ToString("MMMM yyyy", CultureInfo.CurrentUICulture)).Prepend(Strings.AllOpenHours).ToList(),
            SelectedIndex = 0,
        };
        var jobBoxes = new StackPanel();
        var listDaysBox = new CheckBox { Content = Strings.ListDays, IsChecked = true, FontSize = 14, Margin = new Thickness(0, 6, 0, 0) };

        List<TimeEntry> EntriesInPeriod() => periodBox.SelectedIndex <= 0
            ? open
            : [.. open.Where(e => MonthOf(e.Date) == months[periodBox.SelectedIndex - 1])];

        void ListJobs()
        {
            jobBoxes.Children.Clear();
            foreach (var group in EntriesInPeriod().GroupBy(e => jobs[e.JobId]).OrderBy(g => g.Key.Label(), German.Comparer))
            {
                var quantity = group.Sum(e => e.Quantity);
                var total = Money.Round(quantity * group.Key.Rate);
                var text = Strings.JobTotal.With(group.Key.Label(), German.Number(quantity), group.Key.Unit, German.Euro(group.Key.Rate), German.Euro(total));
                var label = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = text };
                jobBoxes.Children.Add(new CheckBox { Tag = group.Key.Id, IsChecked = onlyJobId == null || group.Key.Id == onlyJobId, FontSize = 14, Content = label });
            }
        }

        periodBox.SelectionChanged += (_, _) => ListJobs();
        ListJobs();
        var form = new DialogForm()
            .Add(Strings.Period, periodBox)
            .Add(Strings.SchoolsAndProjects, jobBoxes)
            .Add(listDaysBox);
        while (await App.Shell.AskAsync(Strings.InvoiceTo.With(customerName), form, Strings.CreateDraft))
        {
            var chosen = jobBoxes.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (Guid)c.Tag).ToHashSet();
            try
            {
                return App.Hours.CreateDraft([.. EntriesInPeriod().Where(e => chosen.Contains(e.JobId))], listDaysBox.IsChecked == true);
            }
            catch (InvalidOperationException e)
            {
                form.Error = e.Message;
            }
        }
        return null;
    }

    private static DateOnly MonthOf(DateOnly date) => new(date.Year, date.Month, 1);
}
