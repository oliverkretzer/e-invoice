using System.Windows.Controls;
using System.Windows.Input;
using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

public record TodoRow(string Title, string Text, string Amount, BillingDocument Document);

/// <summary>What needs attention, and the figures of the current year.</summary>
public partial class OverviewView : UserControl
{
    private const int QuoteWarningDays = 7;

    private readonly Company company = App.Billing.Company;
    private readonly List<BillingDocument> documents = App.Store.Documents();

    public OverviewView()
    {
        InitializeComponent();
        ShowTodos();
        ShowFigures();
        ShowUnbilledHours();
        ShowSmallBusinessLimit();
        BackupWarning.Show(App.HasBackupFailed);
        BackupWarning.Text = BackupWarningText();
    }

    private static string BackupWarningText()
    {
        var latest = new AutoBackup(App.Settings.BackupFolder).Latest;
        return latest is { } date
            ? Strings.BackupFailedSince.With(App.Settings.BackupFolder, German.Date(date))
            : Strings.BackupFailedNoneYet.With(App.Settings.BackupFolder);
    }

    private void ShowTodos()
    {
        var overdue = documents.Where(d => d.IsOverdue(App.Today)).OrderBy(d => d.DueDate)
            .Select(d => Row(d, OverdueText(d)));
        var drafts = documents.Where(d => !d.IsLocked)
            .Select(d => Row(d, d.Kind == DocumentKind.Quote ? Strings.TodoQuoteDraft : Strings.TodoInvoiceDraft));
        var expiringQuotes = documents
            .Where(d => d.Kind == DocumentKind.Quote && d.Status == DocumentStatus.Open && d.DueDate < App.Today.AddDays(QuoteWarningDays))
            .Select(d => Row(d, d.DueDate < App.Today ? Strings.TodoQuoteExpired : Strings.TodoQuoteExpires.With(German.Date(d.DueDate))));

        List.ItemsSource = overdue.Concat(drafts).Concat(expiringQuotes).ToList();
        Empty.Show(List.Items.Count == 0);
    }

    private TodoRow Row(BillingDocument document, string text) =>
        new($"{document.Number ?? Strings.StatusDraft} {document.Buyer.Name}".Trim(), text, German.Euro(Gross(document)), document);

    private static string OverdueText(BillingDocument document)
    {
        int days = App.Today.DayNumber - document.DueDate.DayNumber;
        var text = days == 1 ? Strings.TodoOverdueOneDay : Strings.TodoOverdueDays.With(days);
        return document.Reminders.Count == 0 ? text : $"{text}, {Strings.TodoLastReminder.With(German.Date(document.Reminders[^1].Date))}";
    }

    private void ShowFigures()
    {
        var open = documents.Where(d => d.Kind == DocumentKind.Invoice && d.Status == DocumentStatus.Open).ToList();
        var overdue = open.Where(d => d.IsOverdue(App.Today)).ToList();
        YearHeading.Text = App.Today.Year.ToString();
        RevenueAmount.Text = German.Euro(App.Billing.Revenue(App.Today.Year));
        ReceivedAmount.Text = German.Euro(App.Billing.Received(App.Today.Year));
        OpenAmount.Text = German.Euro(open.Sum(Gross));
        OverdueAmount.Text = German.Euro(overdue.Sum(Gross));
        if (overdue.Count > 0)
            OverdueAmount.SetResourceReference(ForegroundProperty, "Bad");
    }

    private void ShowUnbilledHours()
    {
        var jobs = App.Store.Jobs().ToDictionary(j => j.Id);
        var total = App.Hours.OpenEntries()
            .Where(e => jobs.ContainsKey(e.JobId))
            .GroupBy(e => jobs[e.JobId])
            .Sum(group => Money.Round(group.Sum(e => e.Quantity) * group.Key.Rate));
        HoursLabel.Show(jobs.Count > 0);
        HoursAmount.Show(jobs.Count > 0);
        HoursAmount.Text = German.Euro(total);
    }

    private void ShowSmallBusinessLimit()
    {
        SmallBusinessPanel.Show(company.SmallBusiness);
        var revenue = App.Billing.SmallBusinessRevenue(App.Today.Year);
        int nextYear = App.Today.Year + 1;
        RevenueLimit.Maximum = (double)TaxRules.SmallBusinessPreviousYearLimit;
        RevenueLimit.Value = (double)Math.Clamp(revenue, 0, TaxRules.SmallBusinessPreviousYearLimit);
        RevenueLimitText.Text = revenue switch
        {
            > TaxRules.SmallBusinessCurrentYearLimit => Strings.LimitCurrentYearExceeded,
            > TaxRules.SmallBusinessPreviousYearLimit => Strings.LimitPreviousYearExceeded.With(nextYear),
            _ => Strings.LimitRemaining.With(German.Euro(TaxRules.SmallBusinessPreviousYearLimit - revenue), nextYear),
        };
    }

    private decimal Gross(BillingDocument document) => TaxRules.Calculate(document, document.Seller ?? company).Gross;

    private void OnClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickedItem<TodoRow>() is { } row)
            App.Shell.Open(row.Document);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && List.SelectedItem is TodoRow row)
            App.Shell.Open(row.Document);
    }
}
