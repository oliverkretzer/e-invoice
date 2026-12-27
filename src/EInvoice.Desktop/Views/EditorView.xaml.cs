using System.IO;
using System.Windows;
using System.Windows.Controls;
using EInvoice.Core;
using EInvoice.Desktop.Controls;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

/// <summary>
/// Writes a draft with a live preview next to it, either step by step or on a single page.
/// Also edits the template of a series.
/// </summary>
public partial class EditorView : UserControl, ILeaveAware
{
    private readonly BillingDocument document;
    private readonly Series? series;
    private readonly bool isQuote;
    private readonly bool wasSaved;
    private readonly Company company = App.Billing.Company;
    private readonly IReadOnlyList<Article> articles = App.Store.Articles();
    private readonly DocumentWatcher watcher;
    private readonly CustomerPicker customerPicker;
    private bool isClosed;
    private bool hasUnsavedChanges;
    private int previewVersion;

    public EditorView(BillingDocument document, Series? series = null)
    {
        this.document = document;
        this.series = series;
        isQuote = document.Kind == DocumentKind.Quote;
        wasSaved = App.Store.Document(document.Id) != null;
        if (document.Lines.Count == 0)
            document.Lines.Add(NewLine());

        InitializeComponent();
        Country.ItemsSource = Countries.All;
        TaxCaseBox.ItemsSource = Choices.TaxCasesFor(company);
        DataContext = document;
        customerPicker = CreateCustomerPicker();
        AdaptToDocument();
        InitializeAssistant();
        watcher = new DocumentWatcher(document, OnDocumentChanged, OnDocumentSettled);
        ShowPreview();
        InitializeSteps();
    }

    private bool HasInput => document.Buyer.Name != "" || document.FilledLines.Any();

    public void OnLeaving()
    {
        ElementExtensions.CommitFocusedField();
        assistantCancellation.Cancel();
        dictation.Dispose();
        if (!isClosed)
        {
            watcher.Stop();
            Save();
        }
        isClosed = true;
    }

    private CustomerPicker CreateCustomerPicker()
    {
        var customers = App.Store.Customers();
        var picker = new CustomerPicker(customers);
        picker.Picked += customer =>
        {
            document.Buyer = customer == null ? new Customer() : Json.Clone(customer);
            CustomerFields.Show(true);
            if (customer == null)
                Dispatcher.BeginInvoke(CustomerName.Focus);
        };
        PickerHost.Content = picker;
        Accessibility.NameFields(CustomerFields);
        // Without saved customers there is nothing to choose from, so show the empty fields right away
        PickerHost.Show(customers.Count > 0);
        CustomerFields.Show(customers.Count == 0);
        MoreCustomerFields.IsExpanded = document.Buyer.VatId != "" || document.Buyer.BuyerReference != "";
        return picker;
    }

    /// <summary>Shows only the fields and labels that make sense for an invoice, a quote or a template.</summary>
    private void AdaptToDocument()
    {
        bool isTemplate = series != null;
        Heading.Text = isTemplate ? Strings.TemplateHeading.With(series!.Name) : isQuote ? Strings.WriteQuote : Strings.WriteInvoice;
        IssueButton.Content = isTemplate ? Strings.SaveTemplate : isQuote ? Strings.CreateQuote : Strings.IssueInvoice;
        IssueDateField.Header = isQuote ? Strings.QuoteDate : Strings.InvoiceDate;
        DaysField.Header = isQuote ? Strings.ValidForDays : Strings.PayableInDays;
        DatesHeading.Text = isQuote ? Strings.DateAndValidity : Strings.DateAndPayment;

        SeriesButton.Show(!isQuote && !isTemplate);
        DeleteButton.Show(!isTemplate);
        FormatField.Show(!isQuote);
        OrderNumberField.Show(!isQuote);
        IssueDateField.Show(!isTemplate);
        ServiceFromField.Show(!isQuote && !isTemplate);
        ServiceToField.Show(!isQuote && !isTemplate);
    }

    /// <summary>A new line with the unit and VAT rate of the previous one.</summary>
    private DocumentLine NewLine() => document.Lines.LastOrDefault() is { } last
        ? new DocumentLine { Unit = last.Unit, VatRate = last.VatRate }
        : new DocumentLine();

    private void OnDocumentChanged()
    {
        hasUnsavedChanges = true;
        ShowSummary();
    }

    private void OnDocumentSettled()
    {
        if (isClosed)
            return;
        Save();
        ShowPreview();
    }

    /// <summary>Drafts are saved automatically as soon as they contain something. Templates are saved explicitly.</summary>
    private void Save()
    {
        if (series != null || !hasUnsavedChanges || !(HasInput || wasSaved))
            return;
        App.Store.Save(document);
        hasUnsavedChanges = false;
    }

    private async void ShowPreview()
    {
        int version = ++previewVersion;
        var snapshot = Json.Clone(document);
        try
        {
            var pages = await Task.Run(() => PdfRenderer.PreviewPages(snapshot, company).Select(Images.Load).ToList());
            if (version == previewVersion && !isClosed)
                Pages.ItemsSource = pages;
        }
        catch (Exception e)
        {
            App.Log(e);
        }
    }

    private void OnArticleBoxLoaded(object sender, RoutedEventArgs e)
    {
        var box = (SuggestBox)sender;
        if (box.Source != null)
            return;
        box.Source = articles;
        box.Picked += (source, item) =>
        {
            var article = (Article)item;
            var line = source.Item<DocumentLine>();
            line.Name = article.Name;
            line.Details = article.Details;
            line.Unit = article.Unit;
            line.UnitPrice = article.UnitPrice;
            line.VatRate = article.VatRate;
        };
    }

    private void OnAddLine(object sender, RoutedEventArgs e) => document.Lines.Add(NewLine());

    private void OnRemoveLine(object sender, RoutedEventArgs e) => document.Lines.Remove(sender.Item<DocumentLine>());

    private async void OnIssue(object sender, RoutedEventArgs e)
    {
        ElementExtensions.CommitFocusedField();
        if (series != null)
        {
            App.Billing.SaveTemplate(series);
            App.Shell.Go(Section.Series);
            App.Shell.Toast(Strings.TemplateSaved);
            return;
        }

        var issues = GetIssues();
        var blocking = issues.Where(i => i.Blocking).ToList();
        if (blocking.Count > 0)
            await AskToCompleteAsync(blocking);
        else if (await ConfirmIssueAsync(issues))
            Issue();
    }

    private async Task AskToCompleteAsync(List<Issue> blocking)
    {
        bool companyIncomplete = blocking.Any(IsCompanyIssue);
        var confirm = companyIncomplete ? Strings.OpenSettings : Strings.Complete;
        if (!await App.Shell.AskAsync(Strings.InformationMissing, BulletList(blocking), confirm, showCancel: companyIncomplete, cancel: Strings.Close))
            return;
        if (companyIncomplete)
            App.Shell.Go(Section.Settings);
        else
            CurrentStep = FirstOpenStep();
    }

    /// <summary>Asks before issuing. A draft with an older date can be changed to today, because the payment term starts with it.</summary>
    private async Task<bool> ConfirmIssueAsync(List<Issue> hints)
    {
        var text = (isQuote ? Strings.CreateQuoteHint : Strings.IssueInvoiceHint).With(document.Buyer.Name, Total.Text);
        if (hints.Count > 0)
            text += $"\n\n{Strings.PleaseNote}\n{BulletList(hints)}";
        bool isBackdated = document.IssueDate < App.Today;
        var useToday = new CheckBox { Content = Strings.UseToday.With(German.Date(App.Today)), IsChecked = true };
        object body = !isBackdated ? text : new DialogForm()
            .Add(new TextBlock
            {
                Text = $"{text}\n\n{Strings.IssueDateInPast.With(German.Date(document.IssueDate))}",
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 21,
            })
            .Add(useToday);
        if (!await App.Shell.AskAsync(
            isQuote ? Strings.CreateQuoteQuestion : Strings.IssueInvoiceQuestion, body, isQuote ? Strings.Create : Strings.Issue))
        {
            return false;
        }
        if (isBackdated && useToday.IsChecked == true)
            document.IssueDate = App.Today;
        return true;
    }

    private void Issue()
    {
        watcher.Stop();
        var (issued, file) = App.Billing.Issue(document);
        isClosed = true;
        App.Shell.Open(issued);
        try
        {
            var path = OutputFiles.Save(file, issued.IssueDate.Year);
            App.Shell.Toast(Strings.DocumentSaved.With(issued.Number), Strings.OpenFile, () => OutputFiles.Open(path));
        }
        catch (IOException e)
        {
            // The document has been issued, only the copy in the output folder is missing
            App.Shell.Toast($"{Strings.DocumentIssued.With(issued.Number)} {e.Message}");
        }
    }

    private static string BulletList(IEnumerable<Issue> issues) => string.Join("\n", issues.Select(i => "– " + i.Message));

    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        if (HasInput && !await App.Shell.AskAsync(Strings.DeleteDraftQuestion, Strings.DeleteDraftHint, Strings.Delete, isDanger: true))
            return;
        isClosed = true;
        watcher.Stop();
        App.Store.Delete(document);
        App.Shell.Go(MainWindow.SectionOf(document));
    }

    private async void OnCreateSeries(object sender, RoutedEventArgs e)
    {
        ElementExtensions.CommitFocusedField();
        await SeriesView.CreateFromAsync(document);
    }
}
