using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using EInvoice.Core.Resources;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace EInvoice.Core;

/// <summary>Exports a document as an editable Word file. Font sizes are given in half points, as in OpenXML.</summary>
public static class WordExporter
{
    private const string Ink = "1C1F24";
    private const string SoftInk = "5E6672";
    private const string Hairline = "D5D9DF";
    private const string FieldSeparator = "    ";

    /// <summary>Largest logo size in English Metric Units (914,400 per inch).</summary>
    private const double MaxLogoWidth = 2_300_000;
    private const double MaxLogoHeight = 900_000;

    public static byte[] Export(BillingDocument document, Company seller)
    {
        using var stream = new MemoryStream();
        using (var file = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = file.AddMainDocumentPart();
            var body = new Body();
            main.Document = new Document(body);
            var accent = seller.AccentColor.TrimStart('#');

            AddLetterhead(body, main, seller, accent);
            AddAddress(body, document.Buyer, seller);
            AddIntroduction(body, document, accent);
            AddLines(body, document, seller);
            AddTotals(body, document, seller);
            AddClosing(body, document, seller);
            body.Append(new SectionProperties(
                new PageSize { Width = 11906, Height = 16838 },
                new PageMargin { Top = 900, Bottom = 900, Left = 1300, Right = 1200, Header = 500, Footer = 500, Gutter = 0 }));
        }
        return stream.ToArray();
    }

    private static void AddLetterhead(Body body, MainDocumentPart main, Company seller, string accent)
    {
        if (seller.Logo != null && ImageInfo.Read(seller.Logo) is { } logo)
        {
            var alignRight = new ParagraphProperties(new Justification { Val = JustificationValues.Right });
            body.Append(new Paragraph(alignRight, new Run(Picture(main, seller.Logo, logo))));
            return;
        }
        body.Append(TextParagraph(seller.Name, 32, bold: true, color: accent));
        if (!string.IsNullOrWhiteSpace(seller.Tagline))
            body.Append(TextParagraph(seller.Tagline.Trim(), color: SoftInk));
    }

    private static void AddAddress(Body body, Customer buyer, Company seller)
    {
        body.Append(TextParagraph($"{seller.Name}, {seller.Street}, {seller.Zip} {seller.City}", 14, color: SoftInk));
        foreach (var line in DocumentTexts.AddressLines(buyer))
            body.Append(TextParagraph(line, 21, spaceAfter: 0));
        body.Append(TextParagraph(""));
    }

    private static void AddIntroduction(Body body, BillingDocument document, string accent)
    {
        body.Append(TextParagraph($"{DocumentTexts.Title(document)} {DocumentTexts.Number(document)}", 32, bold: true, color: accent));
        if (document.Title != "")
            body.Append(TextParagraph(document.Title, 21, bold: true));
        body.Append(TextParagraph(Facts(document), 18, color: SoftInk));

        if (document.Kind == DocumentKind.Cancellation)
        {
            body.Append(TextParagraph(GermanTexts.CancellationStatement.With(document.CancelsNumber)));
            return;
        }
        body.Append(TextParagraph(DocumentTexts.Salutation(document.Buyer)));
        if (document.Intro != "")
            body.Append(TextParagraph(document.Intro));
    }

    private static string Facts(BillingDocument document)
    {
        var service = document.ServicePeriodEnd is { } end
            ? GermanTexts.WordServicePeriod.With(German.Date(document.ServiceFrom), German.Date(end))
            : $"{GermanTexts.LabelServiceDate}: {German.Date(document.ServiceFrom)}";
        return TextFormat.JoinFilled(FieldSeparator,
            $"{GermanTexts.LabelDate}: {German.Date(document.IssueDate)}",
            document.Kind == DocumentKind.Quote ? "" : service,
            DocumentTexts.Labeled($"{GermanTexts.LabelCustomerNumber}:", document.Buyer.Number),
            DocumentTexts.Labeled($"{GermanTexts.LabelOrderNumber}:", document.OrderNumber));
    }

    private static void AddLines(Body body, BillingDocument document, Company seller)
    {
        bool showsVat = TaxRules.ShowsVat(document, seller);
        string[] headings = showsVat
            ? [GermanTexts.ColumnPosition, GermanTexts.ColumnDescription, GermanTexts.ColumnQuantity, GermanTexts.ColumnUnitPrice, GermanTexts.ColumnVat, GermanTexts.ColumnAmount]
            : [GermanTexts.ColumnPosition, GermanTexts.ColumnDescription, GermanTexts.ColumnQuantity, GermanTexts.ColumnUnitPrice, GermanTexts.ColumnAmount];
        int[] widths = showsVat ? [600, 3900, 1300, 1400, 800, 1400] : [600, 4500, 1400, 1450, 1450];

        var table = new Table(
            new TableProperties(
                new TableWidth { Type = TableWidthUnitValues.Dxa, Width = widths.Sum().ToString() },
                new TableBorders(
                    new BottomBorder { Val = BorderValues.Single, Size = 4, Color = Hairline },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = Hairline }),
                new TableLayout { Type = TableLayoutValues.Fixed }),
            new TableGrid(widths.Select(w => new GridColumn { Width = w.ToString() })));
        table.Append(TableRow(headings, widths, bold: true));

        int position = 0;
        foreach (var line in document.FilledLines)
        {
            var discount = line.Discount == 0 ? "" : GermanTexts.WordLineDiscount.With(German.Number(line.DiscountPercent));
            List<string> cells =
            [
                (++position).ToString(),
                TextFormat.JoinFilled("\n", line.Name, line.Details, discount),
                $"{German.Number(line.Quantity)} {line.Unit}",
                German.Price(line.UnitPrice),
            ];
            if (showsVat)
                cells.Add($"{German.Number(line.VatRate)} %");
            cells.Add(German.Euro(line.Net));
            table.Append(TableRow(cells, widths, bold: false));
        }
        body.Append(table, TextParagraph("", spaceAfter: 0));
    }

    private static void AddTotals(Body body, BillingDocument document, Company seller)
    {
        var totals = TaxRules.Calculate(document, seller);
        if (TaxRules.ShowsVat(document, seller))
        {
            body.Append(TextParagraph($"{GermanTexts.TotalNet}: {German.Euro(totals.Net)}", alignRight: true, spaceAfter: 0));
            foreach (var group in totals.Groups)
            {
                var label = GermanTexts.TotalVat.With(German.Number(group.Rate));
                body.Append(TextParagraph($"{label}: {German.Euro(group.Tax)}", alignRight: true, spaceAfter: 0));
            }
        }
        body.Append(TextParagraph($"{GermanTexts.TotalGross}: {German.Euro(totals.Gross)}", 24, bold: true, alignRight: true));
        if (TaxRules.Note(document, seller) is { } note)
            body.Append(TextParagraph(note));
    }

    private static void AddClosing(Body body, BillingDocument document, Company seller)
    {
        if (document.Closing != "")
            body.Append(TextParagraph(document.Closing));
        body.Append(TextParagraph(document.Kind == DocumentKind.Quote ? DocumentTexts.QuoteValidity(document) : DocumentTexts.PaymentTerms(document)));
        if (document.Kind == DocumentKind.Invoice && seller.Iban != "")
        {
            var reference = GermanTexts.PaymentReference.With(DocumentTexts.Number(document));
            body.Append(TextParagraph($"{seller.Name}, IBAN {Bank.Pretty(seller.Iban)}, {reference}"));
        }
        body.Append(TextParagraph(GermanTexts.Regards, spaceAfter: 0), TextParagraph(seller.Signatory()));

        var imprint = TextFormat.JoinFilled(FieldSeparator,
            DocumentTexts.Labeled(GermanTexts.LabelTaxNumber, seller.TaxNumber),
            DocumentTexts.Labeled(GermanTexts.LabelVatId, seller.VatId),
            seller.Phone,
            seller.Email,
            seller.Register);
        body.Append(TextParagraph(imprint, 15, color: SoftInk));
    }

    private static Paragraph TextParagraph(
        string text, int fontSize = 20, bool bold = false, string color = Ink, bool alignRight = false, int spaceAfter = 120)
    {
        var paragraphProperties = new ParagraphProperties(new SpacingBetweenLines { After = spaceAfter.ToString() });
        if (alignRight)
            paragraphProperties.Append(new Justification { Val = JustificationValues.Right });

        var runProperties = new RunProperties(new RunFonts { Ascii = "Segoe UI", HighAnsi = "Segoe UI" });
        if (bold)
            runProperties.Append(new Bold());
        runProperties.Append(new Color { Val = color }, new FontSize { Val = fontSize.ToString() });

        var run = new Run(runProperties);
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
                run.Append(new Break());
            run.Append(new Text(lines[i]) { Space = SpaceProcessingModeValues.Preserve });
        }
        return new Paragraph(paragraphProperties, run);
    }

    /// <summary>The first two columns (position and description) are aligned left, all numbers right.</summary>
    private static TableRow TableRow(IEnumerable<string> cells, int[] widths, bool bold) => new(cells.Select((text, column) =>
        new TableCell(
            new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Dxa, Width = widths[column].ToString() }),
            TextParagraph(text, 18, bold, alignRight: column > 1, spaceAfter: 40))));

    private static Drawing Picture(MainDocumentPart main, byte[] data, ImageInfo image)
    {
        var part = main.AddImagePart(image.IsPng ? ImagePartType.Png : ImagePartType.Jpeg);
        using (var stream = new MemoryStream(data))
            part.FeedData(stream);

        var scale = Math.Min(MaxLogoWidth / image.Width, MaxLogoHeight / image.Height);
        long width = (long)(image.Width * scale);
        long height = (long)(image.Height * scale);
        var picture = new PIC.Picture(
            new PIC.NonVisualPictureProperties(
                new PIC.NonVisualDrawingProperties { Id = 1, Name = "Logo" },
                new PIC.NonVisualPictureDrawingProperties()),
            new PIC.BlipFill(
                new A.Blip { Embed = main.GetIdOfPart(part) },
                new A.Stretch(new A.FillRectangle())),
            new PIC.ShapeProperties(
                new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = width, Cy = height }),
                new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }));
        return new Drawing(new DW.Inline(
            new DW.Extent { Cx = width, Cy = height },
            new DW.DocProperties { Id = 1, Name = "Logo" },
            new A.Graphic(new A.GraphicData(picture) { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" })));
    }
}
