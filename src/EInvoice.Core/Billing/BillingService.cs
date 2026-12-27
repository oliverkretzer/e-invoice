using System.Text.Json;
using System.Text.Json.Nodes;
using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>The life cycle of invoices and quotes: draft, issue, export, payment, reminder, cancellation.</summary>
public class BillingService(Store store, Func<DateOnly>? clock = null)
{
    private const int MaxFileNameLength = 100;
    private const int MaxReminderLevel = 3;

    private DateOnly Today => clock?.Invoke() ?? DateOnly.FromDateTime(DateTime.Today);

    public Company Company => store.LoadCompany() ?? new Company();

    public BillingDocument New(DocumentKind kind)
    {
        var company = Company;
        bool quote = kind == DocumentKind.Quote;
        return new BillingDocument
        {
            Kind = kind,
            IssueDate = Today,
            ServiceFrom = Today,
            Format = quote ? OutputFormat.Pdf : company.DefaultFormat,
            Days = quote ? company.QuoteValidDays : company.PaymentDays,
            Intro = quote ? GermanTexts.QuoteIntro : company.DefaultIntro,
            Closing = company.DefaultClosing,
            TaxCase = company.TaxFreeTeaching ? TaxCase.Education : TaxCase.Normal,
        };
    }

    /// <summary>
    /// Validates the draft, assigns its number, locks it and remembers customer and articles.
    /// Everything happens in one transaction: if a step fails, the draft stays unchanged and no number is lost.
    /// </summary>
    public (BillingDocument Document, ExportFile File) Issue(BillingDocument draft)
    {
        if (draft.IsLocked)
            throw new InvalidOperationException(Messages.AlreadyIssued);
        var seller = Company;
        ThrowIfInvalid(draft, seller, draft.Format);

        var document = Json.Clone(draft);
        foreach (var empty in document.Lines.Where(l => l.IsEmpty).ToList())
            document.Lines.Remove(empty);

        ExportFile? file = null;
        store.InTransaction(() =>
        {
            RememberCustomer(document);
            RememberArticles(document);
            file = FinalizeAndArchive(document, seller);
        });
        return (document, file!);
    }

    /// <summary>Returns the archived original if there is one, otherwise renders the document in the given format.</summary>
    public ExportFile Export(BillingDocument document, OutputFormat format)
    {
        var seller = document.Seller ?? Company;
        var name = FileName(document, format);
        if (store.Archived(document.Id, name) is { } original)
            return new(name, original);
        if (document.Kind == DocumentKind.Quote && format is OutputFormat.Zugferd or OutputFormat.XRechnung)
            throw new InvalidOperationException(Messages.QuoteFormatUnsupported);
        if (document.IsLocked)
            ThrowIfInvalid(document, seller, format);
        return new(name, format switch
        {
            OutputFormat.Zugferd => PdfRenderer.RenderZugferd(document, seller),
            OutputFormat.XRechnung => EInvoiceXml.Create(document, seller, format),
            OutputFormat.Word => WordExporter.Export(document, seller),
            _ => PdfRenderer.Render(document, seller),
        });
    }

    /// <summary>Issues a cancellation invoice that offsets the original completely.</summary>
    public (BillingDocument Cancellation, ExportFile File) Cancel(BillingDocument original)
    {
        original = store.Document(original.Id) ?? throw new InvalidOperationException(Messages.InvoiceNotFound);
        if (original.Kind != DocumentKind.Invoice || original.Status is not (DocumentStatus.Open or DocumentStatus.Paid))
            throw new InvalidOperationException(Messages.OnlyIssuedCanBeCancelled);

        var cancellation = Json.Clone(original);
        cancellation.Id = Guid.NewGuid();
        cancellation.Kind = DocumentKind.Cancellation;
        cancellation.Status = DocumentStatus.Draft;
        cancellation.Number = null;
        cancellation.PaidOn = null;
        cancellation.Reminders = [];
        cancellation.IssueDate = Today;
        cancellation.Intro = "";
        cancellation.Closing = "";
        cancellation.Days = 0;
        cancellation.CancelsNumber = original.Number;
        cancellation.CancelsDate = original.IssueDate;
        foreach (var line in cancellation.Lines)
            line.Quantity = -line.Quantity;

        ExportFile? file = null;
        store.InTransaction(() =>
        {
            file = FinalizeAndArchive(cancellation, original.Seller!);
            original.Status = DocumentStatus.Cancelled;
            original.CancelledByNumber = cancellation.Number;
            store.Save(original);
        });
        return (cancellation, file!);
    }

    /// <summary>Changes an issued invoice: cancels it and creates a new draft with the same content and service period.</summary>
    public (BillingDocument Draft, BillingDocument Cancellation, ExportFile File) Correct(BillingDocument original)
    {
        if (store.Document(original.Id)?.Status != DocumentStatus.Open)
            throw new InvalidOperationException(Messages.OnlyOpenCanBeEdited);
        var (cancellation, file) = Cancel(original);
        var draft = CopyAs(store.Document(original.Id)!, DocumentKind.Invoice);
        draft.ServiceFrom = original.ServiceFrom;
        draft.ServiceTo = original.ServiceTo;
        store.Save(draft);
        return (draft, cancellation, file);
    }

    /// <summary>Saves a customer and brings open drafts up to date. What was changed in a draft itself stays as it is.</summary>
    public void SaveCustomer(Customer customer) => store.InTransaction(() => UpdateCustomer(customer));

    /// <summary>All recurring invoices. Their templates show the current details of the customer.</summary>
    public List<Series> AllSeries()
    {
        var customers = store.Customers().ToDictionary(c => c.Id);
        var all = store.AllSeries();
        foreach (var series in all)
        {
            if (customers.TryGetValue(series.Template.Buyer.Id, out var customer))
                series.Template.Buyer = Json.Clone(customer);
        }
        return all;
    }

    /// <summary>Saves a recurring invoice after its template was edited, and remembers the customer like issuing does.</summary>
    public void SaveTemplate(Series series) => store.InTransaction(() =>
    {
        if (!string.IsNullOrWhiteSpace(series.Template.Buyer.Name))
            RememberCustomer(series.Template);
        store.Save(series);
    });

    /// <summary>Marks an invoice as paid, or as open again if <paramref name="paidOn"/> is null.</summary>
    public void SetPaid(BillingDocument invoice, DateOnly? paidOn)
    {
        if (invoice.Kind != DocumentKind.Invoice || invoice.Status is not (DocumentStatus.Open or DocumentStatus.Paid))
            throw new InvalidOperationException(Messages.OnlyOpenCanBePaid);
        invoice.PaidOn = paidOn;
        invoice.Status = paidOn == null ? DocumentStatus.Open : DocumentStatus.Paid;
        store.Save(invoice);
    }

    public void SetQuoteStatus(BillingDocument quote, DocumentStatus status)
    {
        quote.Status = status;
        store.Save(quote);
    }

    public ExportFile Remind(BillingDocument invoice, DateOnly dueDate, decimal fee)
    {
        if (invoice.Kind != DocumentKind.Invoice || invoice.Status != DocumentStatus.Open)
            throw new InvalidOperationException(Messages.OnlyOpenCanBeReminded);

        int previous = invoice.Reminders.Count;
        var reminder = new Reminder(Math.Min(previous + 1, MaxReminderLevel), Today, dueDate, fee);
        var suffix = previous == 0 ? GermanTexts.TitleFirstReminder : $"{GermanTexts.TitleSecondReminder} {previous}";
        var name = $"{Path.GetFileNameWithoutExtension(FileName(invoice, OutputFormat.Pdf))} {suffix}.pdf";
        var file = new ExportFile(name, PdfRenderer.RenderReminder(invoice, invoice.Seller ?? Company, reminder));
        store.InTransaction(() =>
        {
            invoice.Reminders.Add(reminder);
            store.Archive(invoice.Id, file);
            store.Save(invoice);
        });
        return file;
    }

    /// <summary>Creates a new draft based on an existing document, e.g. an invoice from a quote.</summary>
    public BillingDocument CopyAs(BillingDocument source, DocumentKind kind)
    {
        var draft = New(kind);
        var copy = Json.Clone(source);
        draft.Buyer = store.Customers().FirstOrDefault(c => c.Id == copy.Buyer.Id) ?? copy.Buyer;
        draft.Lines = copy.Lines;
        draft.Title = copy.Title;
        draft.OrderNumber = copy.OrderNumber;
        draft.TaxCase = copy.TaxCase;
        if (source.Kind == kind)
        {
            draft.Intro = copy.Intro;
            draft.Closing = copy.Closing;
            draft.Days = copy.Days;
            draft.Format = copy.Format;
        }
        if (source.Status == DocumentStatus.Cancelled && kind == DocumentKind.Invoice)
            MoveHours(source.Id, draft.Id);
        return draft;
    }

    /// <summary>Creates drafts for all recurring invoices that are due and returns them.</summary>
    public List<BillingDocument> RunSeries()
    {
        var created = new List<BillingDocument>();
        foreach (var series in store.AllSeries().Where(s => s.Active && s.IntervalMonths > 0))
        {
            while (series.Next <= Today && !series.HasEnded)
            {
                var draft = CopyAs(series.Template, DocumentKind.Invoice);
                draft.ServiceFrom = series.Next;
                draft.ServiceTo = series.Occurrence(series.Created + 1).AddDays(-1);
                store.InTransaction(() =>
                {
                    store.Save(draft);
                    series.Created++;
                    store.Save(series);
                });
                created.Add(draft);
            }
        }
        return created;
    }

    /// <summary>Net revenue of a year by invoice date. Cancellations offset the original invoice.</summary>
    public decimal Revenue(int year)
    {
        var company = Company;
        return store.Documents()
            .Where(d => d.Kind != DocumentKind.Quote && d.Number != null && d.IssueDate.Year == year)
            .Sum(d => TaxRules.Calculate(d, d.Seller ?? company).Net);
    }

    /// <summary>
    /// Revenue that counts towards the limits of § 19 UStG: payments received in that year, less refunds.
    /// Exempt teaching does not count (§ 19 para. 2 UStG).
    /// </summary>
    public decimal SmallBusinessRevenue(int year) =>
        PaidTotals(year, d => d.TaxCase != TaxCase.Education).Sum(t => t.Net);

    /// <summary>Payments received in a year including VAT, less refunds.</summary>
    public decimal Received(int year) => PaidTotals(year, _ => true).Sum(t => t.Gross);

    private IEnumerable<Totals> PaidTotals(int year, Func<BillingDocument, bool> counts)
    {
        var company = Company;
        return Payments.Of(store.Documents())
            .Where(p => p.Date.Year == year && counts(p.Document))
            .Select(p => TaxRules.Calculate(p.Document, p.Document.Seller ?? company));
    }

    public static string FileName(BillingDocument document, OutputFormat format)
    {
        var name = $"{document.Number ?? GermanTexts.Draft} {document.Buyer.Name}".Trim();
        foreach (var invalid in Path.GetInvalidFileNameChars())
            name = name.Replace(invalid, '_');
        if (name.Length > MaxFileNameLength)
            name = name[..MaxFileNameLength];
        return name.TrimEnd('.', ' ') + format switch
        {
            OutputFormat.XRechnung => " XRechnung.xml",
            OutputFormat.Zugferd => " ZUGFeRD.pdf",
            OutputFormat.Word => ".docx",
            _ => ".pdf",
        };
    }

    private static void ThrowIfInvalid(BillingDocument document, Company seller, OutputFormat format)
    {
        var errors = Validator.Document(document, seller, format).Where(i => i.Blocking).ToList();
        if (errors.Count > 0)
            throw new InvalidDocumentException(errors);
    }

    /// <summary>Must run inside a transaction so that the number is released if a later step fails.</summary>
    private ExportFile FinalizeAndArchive(BillingDocument document, Company seller)
    {
        var pattern = document.Kind == DocumentKind.Quote ? seller.QuotePattern : seller.InvoicePattern;
        document.Seller = Json.Clone(seller);
        document.Number = store.TakeNumber(document.Kind, pattern, document.IssueDate);
        document.Status = document.Kind == DocumentKind.Cancellation ? DocumentStatus.Settled : DocumentStatus.Open;

        var file = Export(document, document.Format);
        store.Archive(document.Id, file);
        store.Save(document);
        return file;
    }

    private void RememberCustomer(BillingDocument document)
    {
        var buyer = document.Buyer;
        var customers = store.Customers();
        var match = customers.FirstOrDefault(c => c.Id == buyer.Id);
        if (match != null && !TextFormat.SameText(match.Name, buyer.Name))
        {
            // The name was replaced in the document: this is a new customer, the old entry stays untouched
            buyer.Id = Guid.NewGuid();
            buyer.Number = "";
            buyer.Notes = "";
            match = null;
        }
        // Typed again instead of picked from the list: continue the existing entry rather than creating a duplicate
        match ??= customers.FirstOrDefault(c => TextFormat.SameText(c.Name, buyer.Name) && TextFormat.SameText(c.Zip, buyer.Zip));
        if (match != null)
        {
            buyer.Id = match.Id;
            if (buyer.Number == "")
                buyer.Number = match.Number;
            if (buyer.Notes == "")
                buyer.Notes = match.Notes;
        }
        UpdateCustomer(buyer);
    }

    /// <summary>Must run inside a transaction so that customer and drafts change together.</summary>
    private void UpdateCustomer(Customer customer)
    {
        var previous = store.Customers().FirstOrDefault(c => c.Id == customer.Id);
        store.Save(customer);
        if (previous == null)
            return;
        foreach (var draft in store.Documents().Where(d => !d.IsLocked && d.Buyer.Id == customer.Id))
        {
            draft.Buyer = Merge(previous, customer, draft.Buyer);
            store.Save(draft);
        }
    }

    /// <summary>Applies the changes between two versions of a customer to a copy, except where the copy differs already.</summary>
    private static Customer Merge(Customer previous, Customer current, Customer copy)
    {
        var before = JsonSerializer.SerializeToNode(previous, Json.Options)!.AsObject();
        var after = JsonSerializer.SerializeToNode(current, Json.Options)!.AsObject();
        var merged = JsonSerializer.SerializeToNode(copy, Json.Options)!.AsObject();
        foreach (var (field, value) in after)
        {
            if (JsonNode.DeepEquals(merged[field], before[field]))
                merged[field] = value?.DeepClone();
        }
        return merged.Deserialize<Customer>(Json.Options)!;
    }

    private void RememberArticles(BillingDocument document)
    {
        // Jobs have their own rate and do not belong in the article suggestions
        var jobNames = store.Jobs().Select(j => j.LineName(document.Buyer.Name)).ToList();
        var articles = store.Articles();
        foreach (var line in document.Lines.Where(l => !jobNames.Any(name => TextFormat.SameText(name, l.Name))))
        {
            var article = articles.FirstOrDefault(a => TextFormat.SameText(a.Name, line.Name));
            if (article == null)
            {
                article = new Article { Name = line.Name.Trim() };
                articles.Add(article);
            }
            article.Unit = line.Unit;
            article.UnitPrice = line.UnitPrice;
            article.VatRate = line.VatRate;
            if (line.Details != "")
                article.Details = line.Details;
            store.Save(article);
        }
    }

    /// <summary>Hours of a cancelled invoice move to its new version, otherwise they would be billed twice.</summary>
    private void MoveHours(Guid from, Guid to)
    {
        foreach (var entry in store.TimeEntries().Where(e => e.DocId == from))
        {
            entry.DocId = to;
            store.Save(entry);
        }
    }
}
