using System.Windows;
using System.Windows.Controls;
using EInvoice.Core;
using EInvoice.Desktop.Controls;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

/// <summary>An issued document with everything that can be done with it.</summary>
public partial class DetailView : UserControl
{
    private const int PreviewDpi = 150;
    private const int ReminderDays = 7;

    private readonly BillingDocument document;
    private readonly Company seller;

    public DetailView(BillingDocument document)
    {
        this.document = document;
        seller = document.Seller ?? App.Billing.Company;
        InitializeComponent();
        Fill();
        Loaded += (_, _) => ShowPreview();
    }

    private string Title => document.Kind switch
    {
        DocumentKind.Quote => Strings.QuoteTitle,
        DocumentKind.Cancellation => Strings.CancellationTitle,
        _ => Strings.InvoiceTitle,
    };

    private async void ShowPreview()
    {
        try
        {
            Pages.ItemsSource = await Task.Run(() => PdfRenderer.PreviewPages(document, seller, PreviewDpi).Select(Images.Load).ToList());
        }
        catch (Exception e)
        {
            App.Log(e);
        }
    }

    private void Fill()
    {
        var status = StatusDisplay.For(document);
        Heading.Text = Title.With(document.Number);
        State.Text = status.Text;
        State.SetResourceReference(ForegroundProperty, status.Brush);
        Amount.Text = German.Euro(TaxRules.Calculate(document, seller).Gross);
        Facts.Text = string.Join("\n", GetFacts());
        AddActions();
        AddExports();
    }

    private IEnumerable<string> GetFacts()
    {
        yield return document.Buyer.Display;
        yield return (document.Kind == DocumentKind.Quote ? Strings.QuotedOn : Strings.IssuedOn).With(German.Date(document.IssueDate));
        if (document.Kind == DocumentKind.Quote)
            yield return Strings.ValidUntil.With(German.Date(document.DueDate));
        if (document.Kind == DocumentKind.Invoice)
            yield return Strings.DueOn.With(German.Date(document.DueDate));
        if (document.PaidOn is { } paidOn)
            yield return Strings.PaidOn.With(German.Date(paidOn));
        if (document.CancelsNumber != null)
            yield return Strings.Cancels.With(document.CancelsNumber);
        if (document.CancelledByNumber != null)
            yield return Strings.CancelledBy.With(document.CancelledByNumber);
        foreach (var reminder in document.Reminders)
        {
            var text = (reminder.Level == 1 ? Strings.FirstReminderSent : Strings.ReminderSent).With(German.Date(reminder.Date), German.Date(reminder.DueDate));
            yield return reminder.Fee > 0 ? $"{text}, {Strings.ReminderFee.With(German.Euro(reminder.Fee))}" : text;
        }
    }

    private void AddActions()
    {
        bool isInvoice = document.Kind == DocumentKind.Invoice;
        bool isQuote = document.Kind == DocumentKind.Quote;
        bool isOpen = document.Status == DocumentStatus.Open;
        bool isPaid = document.Status == DocumentStatus.Paid;

        Actions.Children.Clear();
        if (isInvoice && isOpen)
            AddAction(Strings.MarkAsPaid, "Primary", MarkAsPaidAsync);
        if (isQuote)
            AddAction(Strings.ConvertToInvoice, "Primary", ConvertToInvoice);
        AddAction(Strings.SendByMail, "Quiet", SendByMail);
        if (isInvoice && isOpen)
        {
            AddAction(Strings.Edit, "Quiet", CorrectAsync);
            AddAction(ReminderLabel, "Quiet", RemindAsync);
        }
        if (isQuote && isOpen)
            AddAction(Strings.QuoteWasRejected, "Quiet", RejectQuote);
        if (isPaid)
            AddAction(Strings.UndoPayment, "Quiet", UndoPayment);
        if (document.Kind != DocumentKind.Cancellation)
            AddAction(Strings.CopyAsDraft, "Quiet", CopyAsDraft);
        if (isInvoice)
            AddAction(Strings.CreateSeries, "Quiet", () => SeriesView.CreateFromAsync(document));
        if (isInvoice && (isOpen || isPaid))
            AddAction(Strings.CancelInvoice, "Danger", CancelAsync);
    }

    private void AddAction(string label, string style, Action action) => AddAction(label, style, () =>
    {
        action();
        return Task.CompletedTask;
    });

    private void AddAction(string label, string style, Func<Task> action)
    {
        var button = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 8), Height = 38 };
        button.SetResourceReference(StyleProperty, style);
        button.Click += async (_, _) => await action();
        Actions.Children.Add(button);
    }

    private void AddExports()
    {
        (OutputFormat Format, string Label)[] formats = document.Kind == DocumentKind.Quote
            ? [(OutputFormat.Pdf, "PDF"), (OutputFormat.Word, "Word")]
            : [(OutputFormat.Pdf, "PDF"), (OutputFormat.Zugferd, "ZUGFeRD-PDF"), (OutputFormat.XRechnung, "XRechnung"), (OutputFormat.Word, "Word")];

        Exports.Children.Clear();
        foreach (var (format, label) in formats)
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 0, 8, 8) };
            button.SetResourceReference(StyleProperty, "Quiet");
            button.Click += async (_, _) => await ExportAsync(format);
            Exports.Children.Add(button);
        }
    }

    private async Task ExportAsync(OutputFormat format)
    {
        try
        {
            var path = OutputFiles.Save(App.Billing.Export(document, format), document.IssueDate.Year);
            App.Shell.Toast(Strings.Saved, Strings.ShowInFolder, () => OutputFiles.ShowInFolder(path));
        }
        catch (InvalidDocumentException e)
        {
            var problems = string.Join("\n", e.Issues.Select(i => "– " + i.Message));
            await App.Shell.AskAsync(Strings.FormatNotPossible, $"{problems}\n\n{Strings.FormatNotPossibleHint}", Strings.Understood, showCancel: false);
        }
    }

    private async Task MarkAsPaidAsync()
    {
        var date = new DateBox { Value = App.Today };
        if (!await App.Shell.AskAsync(Strings.PaymentReceived, new DialogForm().Add(Strings.PaidOnLabel, date), Strings.MarkAsPaid))
            return;
        App.Billing.SetPaid(document, date.Value ?? App.Today);
        Fill();
    }

    private void UndoPayment()
    {
        App.Billing.SetPaid(document, null);
        Fill();
    }

    private string ReminderLabel => document.Reminders.Count == 0 ? Strings.WriteFirstReminder : Strings.WriteReminder;

    private async Task RemindAsync()
    {
        var dueDate = new DateBox { Value = App.Today.AddDays(ReminderDays) };
        var feeBox = new TextBox { Text = German.PriceNumber(0) };
        var form = new DialogForm().Add(Strings.NewDueDate, dueDate).Add(Strings.ReminderFeeLabel, feeBox);
        decimal fee;
        while (true)
        {
            if (!await App.Shell.AskAsync(ReminderLabel, form, Strings.CreatePdf))
                return;
            if (German.TryParseNumber(feeBox.Text, out fee) && fee >= 0)
                break;
            form.Error = Strings.ReminderFeeInvalid;
        }
        var file = App.Billing.Remind(document, dueDate.Value ?? App.Today.AddDays(ReminderDays), fee);
        Fill();
        var path = OutputFiles.Save(file, App.Today.Year);
        App.Shell.Toast(Strings.LetterSaved, Strings.OpenFile, () => OutputFiles.Open(path));
    }

    /// <summary>
    /// Opens a prepared e-mail and shows the file next to it, because mailto links cannot carry attachments.
    /// </summary>
    private void SendByMail()
    {
        var path = OutputFiles.Save(App.Billing.Export(document, document.Format), document.IssueDate.Year);
        var subject = $"{DocumentTexts.Title(document)} {document.Number}";
        var body = DocumentTexts.MailBody(document, seller);
        OutputFiles.ShowInFolder(path);
        OutputFiles.Open($"mailto:{Uri.EscapeDataString(document.Buyer.Email)}?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(body)}");
        App.Shell.Toast(Strings.DragFileIntoMail);
    }

    private void ConvertToInvoice()
    {
        if (document.Status != DocumentStatus.Accepted)
            App.Billing.SetQuoteStatus(document, DocumentStatus.Accepted);
        SaveAndEdit(App.Billing.CopyAs(document, DocumentKind.Invoice));
    }

    private void RejectQuote()
    {
        App.Billing.SetQuoteStatus(document, DocumentStatus.Rejected);
        Fill();
    }

    private void CopyAsDraft() => SaveAndEdit(App.Billing.CopyAs(document, document.Kind));

    private static void SaveAndEdit(BillingDocument draft)
    {
        App.Store.Save(draft);
        App.Shell.Edit(draft);
    }

    private async Task CorrectAsync()
    {
        if (!await App.Shell.AskAsync(Strings.EditIssuedQuestion.With(document.Number), Strings.EditIssuedHint, Strings.CancelAndEdit))
            return;
        var (draft, cancellation, file) = App.Billing.Correct(document);
        App.Shell.Edit(draft);
        var path = OutputFiles.Save(file, cancellation.IssueDate.Year);
        App.Shell.Toast(Strings.CancelledNewVersion.With(document.Number), Strings.OpenCancellation, () => OutputFiles.Open(path));
    }

    private async Task CancelAsync()
    {
        var question = Strings.CancelInvoiceQuestion.With(document.Number);
        if (!await App.Shell.AskAsync(question, Strings.CancelInvoiceHint, Strings.CancelInvoice, cancel: Strings.KeepInvoice, isDanger: true))
            return;
        var (cancellation, file) = App.Billing.Cancel(document);
        App.Shell.Open(cancellation);
        var path = OutputFiles.Save(file, cancellation.IssueDate.Year);
        App.Shell.Toast(Strings.DocumentSaved.With(cancellation.Number), Strings.OpenFile, () => OutputFiles.Open(path));
    }

    private void OnBack(object sender, RoutedEventArgs e) => App.Shell.Go(MainWindow.SectionOf(document));
}
