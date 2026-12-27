using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EInvoice.Core;
using EInvoice.Core.Resources;
using EInvoice.Desktop.Controls;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

public class DocumentRow(BillingDocument document)
{
    private readonly StatusDisplay status = StatusDisplay.For(document);

    public BillingDocument Document => document;
    public string Number => document.Number ?? Strings.StatusDraft;
    public string Customer { get; } =
        (document.Buyer.Name == "" ? Strings.NoCustomerYet : document.Buyer.Name) + (document.Title == "" ? "" : $" ({document.Title})");
    public string Date => German.Date(document.IssueDate);
    public string Due => document.Kind == DocumentKind.Cancellation || !document.IsLocked
        ? ""
        : Strings.DueUntil.With(document.DueDate.ToString("dd.MM.yy"));
    public string Status => status.Text;
    public string Brush => status.Brush;
    public string Amount { get; } = German.Euro(TaxRules.Calculate(document, document.Seller ?? App.Billing.Company).Gross);
}

/// <summary>The list of invoices (including cancellations) or of quotes.</summary>
public partial class DocumentsView : UserControl
{
    private record StatusFilter(string Label, Func<BillingDocument, bool> Matches)
    {
        public override string ToString() => Label;
    }

    private static readonly StatusFilter All = new(Strings.FilterAll, _ => true);
    private static readonly StatusFilter Drafts = new(Strings.StatusDraft, d => d.Status == DocumentStatus.Draft);
    private static readonly StatusFilter Open = new(Strings.StatusOpen, d => d.Status == DocumentStatus.Open);

    private static readonly StatusFilter[] InvoiceFilters =
    [
        All,
        Drafts,
        Open,
        new(Strings.StatusOverdue, d => d.IsOverdue(App.Today)),
        new(Strings.StatusPaid, d => d.Status == DocumentStatus.Paid),
        new(Strings.StatusCancelled, d => d.Status is DocumentStatus.Cancelled or DocumentStatus.Settled),
    ];

    private static readonly StatusFilter[] QuoteFilters =
    [
        All,
        Drafts,
        Open,
        new(Strings.StatusAccepted, d => d.Status == DocumentStatus.Accepted),
        new(Strings.StatusRejected, d => d.Status == DocumentStatus.Rejected),
    ];

    private readonly bool showsQuotes;
    private readonly List<DocumentRow> rows;

    public DocumentsView(DocumentKind kind)
    {
        showsQuotes = kind == DocumentKind.Quote;
        rows =
        [
            .. App.Store.Documents()
                .Where(d => d.Kind == DocumentKind.Quote == showsQuotes)
                .OrderBy(d => d.IsLocked)
                .Select(d => new DocumentRow(d)),
        ];
        InitializeComponent();
        Heading.Text = showsQuotes ? Strings.Quotes : Strings.Invoices;
        NewButton.Show(showsQuotes);
        ExcelButton.Show(!showsQuotes && rows.Any(r => r.Document.Number != null));
        Filter.ItemsSource = showsQuotes ? QuoteFilters : InvoiceFilters;
        Filter.SelectedIndex = 0;
    }

    private void OnFilterChanged(object sender, RoutedEventArgs e)
    {
        var filter = Filter.SelectedItem as StatusFilter ?? All;
        var query = Search.Text.Trim();
        var hits = rows
            .Where(r => filter.Matches(r.Document))
            .Where(r => query == "" || $"{r.Number} {r.Customer}".Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        List.ItemsSource = hits;
        Empty.Show(hits.Count == 0);
        Empty.Text = rows.Count > 0 ? Strings.NothingMatches : showsQuotes ? Strings.NoQuotesYet : Strings.NoInvoicesYet;
    }

    private void OnNew(object sender, RoutedEventArgs e) => App.Shell.Edit(App.Billing.New(DocumentKind.Quote));

    private void OnClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickedItem<DocumentRow>() is { } row)
            App.Shell.Open(row.Document);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && List.SelectedItem is DocumentRow row)
            App.Shell.Open(row.Document);
    }

    private async void OnExportExcel(object sender, RoutedEventArgs e)
    {
        var issued = rows.Select(r => r.Document).Where(d => d.Number != null).ToList();
        var years = issued.Select(d => d.IssueDate.Year).Distinct().OrderDescending().ToList();
        var yearBox = new ComboBox { ItemsSource = years, SelectedIndex = 0 };
        if (!await App.Shell.AskAsync(Strings.ExportExcelTitle, new DialogForm().Add(Strings.Year, yearBox), Strings.Save))
            return;

        var year = (int)yearBox.SelectedItem;
        var data = ExcelExporter.Export(issued.Where(d => d.IssueDate.Year == year), App.Billing.Company);
        var path = OutputFiles.Save(new ExportFile(GermanTexts.ExcelFileName.With(year), data), year);
        App.Shell.Toast(Strings.InvoiceListSaved, Strings.OpenFile, () => OutputFiles.Open(path));
    }
}
