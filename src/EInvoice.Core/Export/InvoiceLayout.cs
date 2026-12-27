using EInvoice.Core.Resources;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace EInvoice.Core;

/// <summary>The printed page: a business letter following DIN 5008 for invoices, quotes, cancellations and reminders.</summary>
internal sealed class InvoiceLayout(BillingDocument document, Company seller, Reminder? reminder = null) : IDocument
{
    private const float SmallFont = 8.5f;
    private const float FooterFont = 7;

    private static readonly Color Ink = Color.FromHex("#1C1F24");
    private static readonly Color SoftInk = Color.FromHex("#5E6672");
    private static readonly Color Hairline = Color.FromHex("#D5D9DF");

    private readonly Color accent = ParseColor(seller.AccentColor);
    private readonly Totals totals = TaxRules.Calculate(document, seller);
    private readonly bool showsVat = TaxRules.ShowsVat(document, seller);
    private readonly string number = DocumentTexts.Number(document);
    private readonly string title = reminder == null ? DocumentTexts.Title(document) : DocumentTexts.Title(reminder);

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"{title} {number}",
        Author = seller.Name,
        Creator = "EInvoice",
        Language = "de-DE",
    };

    public void Compose(IDocumentContainer container) => container.Page(page =>
    {
        page.Size(PageSizes.A4);
        page.MarginLeft(25, Unit.Millimetre);
        page.MarginRight(20, Unit.Millimetre);
        page.MarginTop(12, Unit.Millimetre);
        page.MarginBottom(10, Unit.Millimetre);
        page.DefaultTextStyle(t => t.FontFamily("Lato").FontSize(9.5f).FontColor(Ink).LineHeight(1.35f));

        page.Header().ShowOnce().Height(28, Unit.Millimetre).Row(ComposeLetterhead);
        page.Content().Column(column =>
        {
            ComposeAddressAndFacts(column);
            ComposeTitle(column);
            if (reminder == null)
                ComposeDocument(column);
            else
                ComposeReminder(column, reminder);
        });
        page.Footer().Column(ComposeFooter);
    });

    private void ComposeLetterhead(RowDescriptor row)
    {
        row.RelativeItem().AlignMiddle().Column(column =>
        {
            if (seller.Logo != null)
                return;
            column.Item().Text(seller.Name).FontSize(17).Bold().FontColor(accent);
            if (!string.IsNullOrWhiteSpace(seller.Tagline))
                column.Item().Text(seller.Tagline.Trim()).FontSize(10).FontColor(SoftInk);
        });
        if (seller.Logo != null)
        {
            row.ConstantItem(65, Unit.Millimetre).AlignRight().AlignMiddle()
                .MaxHeight(26, Unit.Millimetre).Image(seller.Logo).FitArea();
        }
    }

    private void ComposeAddressAndFacts(ColumnDescriptor column)
    {
        // DIN 5008 form B: the address field starts 45 mm below the top edge
        column.Item().PaddingTop(5, Unit.Millimetre).MinHeight(45, Unit.Millimetre).Row(row =>
        {
            row.ConstantItem(85, Unit.Millimetre).Column(address =>
            {
                var sender = TextFormat.JoinFilled(", ", seller.Name, seller.Street, $"{seller.Zip} {seller.City}");
                address.Item().PaddingBottom(9).Text(sender).FontSize(6.5f).FontColor(SoftInk);
                foreach (var line in DocumentTexts.AddressLines(document.Buyer))
                    address.Item().Text(line).FontSize(10.5f);
            });
            row.RelativeItem();
            row.ConstantItem(65, Unit.Millimetre).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                });
                foreach (var (label, value) in Facts())
                {
                    table.Cell().PaddingVertical(1.2f).Text(label).FontColor(SoftInk).FontSize(SmallFont);
                    table.Cell().PaddingVertical(1.2f).AlignRight().Text(value).FontSize(SmallFont);
                }
            });
        });
    }

    private IEnumerable<(string Label, string Value)> Facts()
    {
        bool quote = document.Kind == DocumentKind.Quote;
        if (reminder != null)
            yield return (GermanTexts.LabelDate, German.Date(reminder.Date));
        yield return (quote ? GermanTexts.LabelQuoteNumber : GermanTexts.LabelInvoiceNumber, number);
        yield return (reminder != null ? GermanTexts.LabelInvoiceDate : GermanTexts.LabelDate, German.Date(document.IssueDate));
        if (!quote && document.ServicePeriodEnd is { } end)
        {
            yield return (GermanTexts.LabelServiceFrom, German.Date(document.ServiceFrom));
            yield return (GermanTexts.LabelServiceTo, German.Date(end));
        }
        else if (!quote)
        {
            yield return (GermanTexts.LabelServiceDate, German.Date(document.ServiceFrom));
        }
        if (document.Buyer.Number != "")
            yield return (GermanTexts.LabelCustomerNumber, document.Buyer.Number);
        if (!string.IsNullOrWhiteSpace(document.OrderNumber))
            yield return (GermanTexts.LabelOrderNumber, document.OrderNumber.Trim());
        if (document.Buyer.VatId != "")
            yield return (GermanTexts.LabelBuyerVatId, document.Buyer.VatId);
        if (document.Buyer.BuyerReference != "")
            yield return (GermanTexts.LabelBuyerReference, document.Buyer.BuyerReference);
    }

    private void ComposeTitle(ColumnDescriptor column)
    {
        var heading = reminder == null ? $"{title} {number}" : GermanTexts.ReminderHeading.With(title, number);
        column.Item().PaddingTop(8, Unit.Millimetre).Text(heading).FontSize(16).Bold().FontColor(accent);
        if (!string.IsNullOrWhiteSpace(document.Title))
            column.Item().Text(document.Title.Trim()).FontSize(10.5f).SemiBold();
    }

    private void ComposeDocument(ColumnDescriptor column)
    {
        if (document.Kind == DocumentKind.Cancellation)
        {
            var original = document.CancelsDate is { } date
                ? GermanTexts.NumberAndDate.With(document.CancelsNumber, German.Date(date))
                : document.CancelsNumber;
            column.Item().PaddingTop(8).Text(GermanTexts.CancellationStatement.With(original));
        }
        else
        {
            column.Item().PaddingTop(8).Text(DocumentTexts.Salutation(document.Buyer));
            if (!string.IsNullOrWhiteSpace(document.Intro))
                column.Item().PaddingTop(4).Text(document.Intro.Trim());
        }

        column.Item().PaddingTop(14).Table(ComposeLines);
        column.Item().PaddingTop(8).ShowEntire().AlignRight().Width(230).Column(ComposeTotals);

        if (TaxRules.Note(document, seller) is { } note)
            column.Item().PaddingTop(10).Text(note);
        if (!string.IsNullOrWhiteSpace(document.Closing))
            column.Item().PaddingTop(8).Text(document.Closing.Trim());
        if (document.Kind == DocumentKind.Quote)
            column.Item().PaddingTop(8).Text(DocumentTexts.QuoteValidity(document));
        else
            ComposePayment(column, totals.Gross, DocumentTexts.PaymentTerms(document));
        ComposeSignature(column);
    }

    private void ComposeLines(TableDescriptor table)
    {
        table.ColumnsDefinition(columns =>
        {
            columns.ConstantColumn(22);
            columns.RelativeColumn();
            columns.ConstantColumn(72);
            columns.ConstantColumn(68);
            if (showsVat)
                columns.ConstantColumn(38);
            columns.ConstantColumn(72);
        });

        table.Header(header =>
        {
            IContainer HeaderCell() => header.Cell().BorderBottom(1.2f).BorderColor(accent).PaddingBottom(4);
            void Heading(IContainer cell, string text) => cell.Text(text).FontSize(SmallFont).SemiBold();

            Heading(HeaderCell(), GermanTexts.ColumnPosition);
            Heading(HeaderCell(), GermanTexts.ColumnDescription);
            Heading(HeaderCell().AlignRight(), GermanTexts.ColumnQuantity);
            Heading(HeaderCell().AlignRight(), GermanTexts.ColumnUnitPrice);
            if (showsVat)
                Heading(HeaderCell().AlignRight(), GermanTexts.ColumnVat);
            Heading(HeaderCell().AlignRight(), GermanTexts.ColumnAmount);
        });

        int position = 0;
        foreach (var line in document.FilledLines)
        {
            IContainer Cell() => table.Cell().BorderBottom(0.5f).BorderColor(Hairline).PaddingVertical(5);

            Cell().Text((++position).ToString()).FontColor(SoftInk);
            Cell().PaddingRight(8).Column(column =>
            {
                column.Item().Text(line.Name.Trim()).SemiBold();
                if (!string.IsNullOrWhiteSpace(line.Details))
                    column.Item().Text(line.Details.Trim()).FontSize(SmallFont).FontColor(SoftInk);
                if (line.Discount != 0)
                {
                    var discount = GermanTexts.LineDiscount.With(German.Number(line.DiscountPercent), German.Euro(-line.Discount));
                    column.Item().Text(discount).FontSize(SmallFont).FontColor(SoftInk);
                }
            });
            Cell().AlignRight().Text($"{German.Number(line.Quantity)} {line.Unit}");
            Cell().AlignRight().Text(German.Price(line.UnitPrice));
            if (showsVat)
                Cell().AlignRight().Text($"{German.Number(line.VatRate)} %");
            Cell().AlignRight().Text(German.Euro(line.Net));
        }
    }

    private void ComposeTotals(ColumnDescriptor column)
    {
        void Line(string label, decimal amount) => column.Item().PaddingVertical(1.5f).Row(row =>
        {
            row.RelativeItem().Text(label).FontColor(SoftInk);
            row.AutoItem().Text(German.Euro(amount));
        });

        if (showsVat)
        {
            Line(GermanTexts.TotalNet, totals.Net);
            foreach (var group in totals.Groups)
                Line(GermanTexts.TotalVatOnBasis.With(German.Number(group.Rate), German.Euro(group.Basis)), group.Tax);
        }
        column.Item().PaddingTop(4).BorderTop(1.2f).BorderColor(accent).PaddingTop(5).Row(row =>
        {
            row.RelativeItem().Text(GermanTexts.TotalGross).FontSize(12).Bold();
            row.AutoItem().Text(German.Euro(totals.Gross)).FontSize(12).Bold();
        });
    }

    private void ComposePayment(ColumnDescriptor column, decimal amount, string terms)
    {
        bool payable = seller.ShowQrCode && document.Number != null && document.Kind == DocumentKind.Invoice;
        var giroCode = payable ? Bank.GiroCode(seller, amount, document.Number!) : null;
        column.Item().PaddingTop(12).ShowEntire().Row(row =>
        {
            row.RelativeItem().Column(text =>
            {
                text.Item().Text(terms);
                if (document.Kind == DocumentKind.Cancellation || seller.Iban == "")
                    return;
                var account = TextFormat.JoinFilled(", ",
                    seller.Name,
                    DocumentTexts.Labeled("IBAN", Bank.Pretty(seller.Iban)),
                    DocumentTexts.Labeled("BIC", seller.Bic));
                text.Item().PaddingTop(4).Text(GermanTexts.PleaseTransfer);
                text.Item().Text(account);
                text.Item().Text(GermanTexts.PaymentReference.With(document.Number ?? GermanTexts.PaymentReferencePlaceholder));
            });
            if (giroCode == null)
                return;
            row.ConstantItem(78).AlignRight().Column(code =>
            {
                code.Item().Width(68).Image(QrCode(giroCode));
                code.Item().Width(68).AlignCenter().Text(GermanTexts.PayByApp).FontSize(6.5f).FontColor(SoftInk);
            });
        });
    }

    private void ComposeSignature(ColumnDescriptor column) => column.Item().PaddingTop(14).ShowEntire().Column(signature =>
    {
        signature.Item().Text(GermanTexts.Regards);
        signature.Item().Text(seller.Signatory());
    });

    private void ComposeReminder(ColumnDescriptor column, Reminder current)
    {
        var text = current.Level switch
        {
            1 => GermanTexts.FirstReminderText,
            2 => GermanTexts.SecondReminderText,
            _ => GermanTexts.LastReminderText,
        };
        column.Item().PaddingTop(8).Text(DocumentTexts.Salutation(document.Buyer));
        column.Item().PaddingTop(6).Text(text.With(document.Number, German.Date(document.IssueDate), German.Date(document.DueDate)));

        var amountDue = totals.Gross + current.Fee;
        column.Item().PaddingTop(12).Width(260).Column(amounts =>
        {
            IContainer Line() => amounts.Item().PaddingVertical(2);
            void Amount(IContainer container, string label, decimal amount) => container.Row(row =>
            {
                row.RelativeItem().Text(label);
                row.AutoItem().Text(German.Euro(amount));
            });

            Amount(Line(), GermanTexts.InvoiceAmount, totals.Gross);
            if (current.Fee > 0)
                Amount(Line(), GermanTexts.ReminderFee, current.Fee);
            Amount(Line().DefaultTextStyle(t => t.Bold()), GermanTexts.AmountDue, amountDue);
        });
        ComposePayment(column, amountDue, GermanTexts.PleasePayUntil.With(German.Date(current.DueDate)));
        column.Item().PaddingTop(8).Text(GermanTexts.ReminderCrossedPayment);
        ComposeSignature(column);
    }

    private void ComposeFooter(ColumnDescriptor column)
    {
        column.Item().LineHorizontal(0.5f).LineColor(Hairline);
        column.Item().PaddingTop(5).DefaultTextStyle(t => t.FontSize(FooterFont).FontColor(SoftInk).LineHeight(1.3f)).Row(row =>
        {
            void Block(float width, params string[] lines) => row.RelativeItem(width).Column(block =>
            {
                foreach (var line in lines.Where(l => l != ""))
                    block.Item().Text(line);
            });

            Block(1, seller.Name, seller.Tagline, seller.Owner == seller.Name ? "" : seller.Owner, seller.Street, $"{seller.Zip} {seller.City}", seller.Register);
            Block(0.95f, seller.Phone, seller.Email, seller.Website);
            Block(1.35f, DocumentTexts.Labeled("IBAN", Bank.Pretty(seller.Iban)), DocumentTexts.Labeled("BIC", seller.Bic), seller.BankName);
            Block(0.95f, DocumentTexts.Labeled(GermanTexts.LabelTaxNumber, seller.TaxNumber), DocumentTexts.Labeled(GermanTexts.LabelVatId, seller.VatId));
        });
        column.Item().AlignRight().Text(text =>
        {
            text.DefaultTextStyle(t => t.FontSize(FooterFont).FontColor(SoftInk));
            text.Span($"{GermanTexts.Page} ");
            text.CurrentPageNumber();
            text.Span($" {GermanTexts.PageOf} ");
            text.TotalPages();
        });
    }

    private static byte[] QrCode(string payload)
    {
        using var data = QRCodeGenerator.GenerateQrCode(payload, QRCodeGenerator.ECCLevel.M, forceUtf8: true);
        using var code = new PngByteQRCode(data);
        return code.GetGraphic(8, drawQuietZones: false);
    }

    private static Color ParseColor(string hex)
    {
        try
        {
            return Color.FromHex(hex);
        }
        catch (ArgumentException)
        {
            return Color.FromHex(Company.DefaultAccentColor);
        }
    }
}
