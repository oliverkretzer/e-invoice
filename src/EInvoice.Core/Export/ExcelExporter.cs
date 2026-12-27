using ClosedXML.Excel;
using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>Exports the invoices of a year, its payments and the VAT per month, e.g. for the tax advisor.</summary>
public static class ExcelExporter
{
    private const string DateFormat = "dd.mm.yyyy";
    private const string EuroFormat = "#,##0.00 €";

    /// <summary>A column with its heading, cell value and optional number format.</summary>
    private record Column<T>(string Heading, Func<T, XLCellValue> Value, string? Format = null);

    private record InvoiceRow(BillingDocument Document, Company Seller, Totals Totals);

    private record LineRow(InvoiceRow Invoice, DocumentLine Line);

    private record PaymentRow(DateOnly Date, BillingDocument Document, Totals Totals);

    private record VatRow(string Period, VatFigures ByPayment, VatFigures ByService);

    private static readonly Column<InvoiceRow>[] InvoiceColumns =
    [
        new(GermanTexts.ExcelNumber, r => r.Document.Number),
        new(GermanTexts.ExcelKind, r => DocumentTexts.Title(r.Document)),
        new(GermanTexts.LabelDate, r => Date(r.Document.IssueDate), DateFormat),
        new(GermanTexts.LabelServiceFrom, r => Date(r.Document.ServiceFrom), DateFormat),
        new(GermanTexts.LabelServiceTo, r => Date(r.Document.ServiceTo ?? r.Document.ServiceFrom), DateFormat),
        new(GermanTexts.ExcelDue, r => Date(r.Document.DueDate), DateFormat),
        new(GermanTexts.ExcelCustomer, r => r.Document.Buyer.Name),
        new(GermanTexts.ExcelCity, r => r.Document.Buyer.City),
        new(GermanTexts.ExcelCustomerVatId, r => r.Document.Buyer.VatId),
        new(GermanTexts.ExcelNet, r => r.Totals.Net, EuroFormat),
        new(GermanTexts.ExcelVat19, r => TaxAt(r.Totals, TaxRules.StandardRate), EuroFormat),
        new(GermanTexts.ExcelVat7, r => TaxAt(r.Totals, TaxRules.ReducedRate), EuroFormat),
        new(GermanTexts.ExcelGross, r => r.Totals.Gross, EuroFormat),
        new(GermanTexts.ExcelTaxCase, r => TaxCaseName(r.Document, r.Seller)),
        new(GermanTexts.ExcelStatus, r => StatusName(r.Document.Status)),
        new(GermanTexts.ExcelPaidOn, r => r.Document.PaidOn is { } paidOn ? Date(paidOn) : Blank.Value, DateFormat),
    ];

    private static readonly Column<LineRow>[] LineColumns =
    [
        new(GermanTexts.ExcelNumber, r => r.Invoice.Document.Number),
        new(GermanTexts.LabelDate, r => Date(r.Invoice.Document.IssueDate), DateFormat),
        new(GermanTexts.ExcelCustomer, r => r.Invoice.Document.Buyer.Name),
        new(GermanTexts.ColumnDescription, r => r.Line.Name),
        new(GermanTexts.ColumnQuantity, r => r.Line.Quantity),
        new(GermanTexts.ExcelUnit, r => r.Line.Unit),
        new(GermanTexts.ColumnUnitPrice, r => r.Line.UnitPrice, EuroFormat),
        new(GermanTexts.ExcelDiscount, r => r.Line.DiscountPercent),
        new(GermanTexts.ExcelVatRate, r => TaxRules.For(r.Line, r.Invoice.Document, r.Invoice.Seller).Rate),
        new(GermanTexts.ExcelNet, r => r.Line.Net, EuroFormat),
    ];

    private static readonly Column<PaymentRow>[] PaymentColumns =
    [
        new(GermanTexts.ExcelPaidOn, r => Date(r.Date), DateFormat),
        new(GermanTexts.ExcelNumber, r => r.Document.Number),
        new(GermanTexts.ExcelKind, r => DocumentTexts.Title(r.Document)),
        new(GermanTexts.ExcelCustomer, r => r.Document.Buyer.Name),
        new(GermanTexts.ExcelNet, r => r.Totals.Net, EuroFormat),
        new(GermanTexts.ExcelVat, r => r.Totals.Tax, EuroFormat),
        new(GermanTexts.ExcelGross, r => r.Totals.Gross, EuroFormat),
    ];

    private static readonly Column<VatRow>[] VatColumns =
    [
        new(GermanTexts.ExcelPeriod, r => r.Period),
        .. VatColumnsFor(GermanTexts.ExcelByPayment, r => r.ByPayment),
        .. VatColumnsFor(GermanTexts.ExcelByService, r => r.ByService),
    ];

    /// <summary>The years for which there is something to export, newest first.</summary>
    public static List<int> Years(IReadOnlyCollection<BillingDocument> documents)
    {
        var issued = documents.Where(d => d.Number != null && d.Kind != DocumentKind.Quote).ToList();
        return [.. issued.Select(d => d.IssueDate.Year)
            .Concat(issued.Select(d => VatReport.ServiceDate(d).Year))
            .Concat(Payments.Of(issued).Select(p => p.Date.Year))
            .Distinct()
            .OrderDescending()];
    }

    /// <param name="documents">All documents, because payments may belong to invoices of another year.</param>
    /// <param name="currentCompany">Used for documents without a company of their own.</param>
    /// <param name="year">The year to export.</param>
    public static byte[] Export(IReadOnlyCollection<BillingDocument> documents, Company currentCompany, int year)
    {
        var invoices = documents
            .Where(d => d.Number != null && d.Kind != DocumentKind.Quote && d.IssueDate.Year == year)
            .OrderBy(d => d.IssueDate)
            .ThenBy(d => d.Number)
            .Select(d => (Document: d, Seller: d.Seller ?? currentCompany))
            .Select(x => new InvoiceRow(x.Document, x.Seller, TaxRules.Calculate(x.Document, x.Seller)))
            .ToList();
        var lines = invoices.SelectMany(i => i.Document.FilledLines.Select(l => new LineRow(i, l)));

        var payments = Payments.Of(documents)
            .Where(p => p.Date.Year == year)
            .Select(p => new PaymentRow(p.Date, p.Document, TaxRules.Calculate(p.Document, p.Document.Seller ?? currentCompany)));

        using var workbook = new XLWorkbook();
        FillSheet(workbook.AddWorksheet(GermanTexts.ExcelInvoicesSheet), InvoiceColumns, invoices);
        FillSheet(workbook.AddWorksheet(GermanTexts.ExcelLinesSheet), LineColumns, lines);
        FillSheet(workbook.AddWorksheet(GermanTexts.ExcelPaymentsSheet), PaymentColumns, payments);
        FillVatSheet(workbook.AddWorksheet(GermanTexts.ExcelVatSheet), VatReport.Create(documents, currentCompany, year), year);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static IEnumerable<Column<VatRow>> VatColumnsFor(string method, Func<VatRow, VatFigures> figures) =>
    [
        new($"{method}: {GermanTexts.ExcelNet19}", r => figures(r).Net19, EuroFormat),
        new($"{method}: {GermanTexts.ExcelVat19}", r => figures(r).Tax19, EuroFormat),
        new($"{method}: {GermanTexts.ExcelNet7}", r => figures(r).Net7, EuroFormat),
        new($"{method}: {GermanTexts.ExcelVat7}", r => figures(r).Tax7, EuroFormat),
        new($"{method}: {GermanTexts.ExcelNetWithoutVat}", r => figures(r).NetWithoutVat, EuroFormat),
    ];

    /// <summary>The months, each quarter and the year. The sums are bold.</summary>
    private static void FillVatSheet(IXLWorksheet sheet, List<VatMonth> months, int year)
    {
        VatRow Sum(string period, IReadOnlyCollection<VatMonth> part) =>
            new(period, VatFigures.Sum(part.Select(m => m.ByPayment)), VatFigures.Sum(part.Select(m => m.ByService)));

        var rows = new List<VatRow>();
        foreach (var quarter in months.Chunk(3))
        {
            rows.AddRange(quarter.Select(m => new VatRow(German.Culture.DateTimeFormat.GetMonthName(m.Month), m.ByPayment, m.ByService)));
            rows.Add(Sum(GermanTexts.ExcelQuarter.With(quarter[^1].Month / 3), quarter));
        }
        rows.Add(Sum(year.ToString(), months));
        FillSheet(sheet, VatColumns, rows);

        const int rowsPerQuarter = 4;
        for (int i = rowsPerQuarter; i <= rows.Count; i += rowsPerQuarter)
            sheet.Row(i + 1).Style.Font.Bold = true;
        sheet.LastRowUsed()!.Style.Font.Bold = true;
        sheet.Cell(rows.Count + 3, 1).Value = GermanTexts.ExcelVatHint;
    }

    private static void FillSheet<T>(IXLWorksheet sheet, Column<T>[] columns, IEnumerable<T> rows)
    {
        for (int i = 0; i < columns.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = columns[i].Heading;
            if (columns[i].Format is { } format)
                sheet.Column(i + 1).Style.NumberFormat.Format = format;
        }
        int rowNumber = 1;
        foreach (var row in rows)
        {
            rowNumber++;
            for (int i = 0; i < columns.Length; i++)
                sheet.Cell(rowNumber, i + 1).Value = columns[i].Value(row);
        }
        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()!.SetAutoFilter();
        sheet.Columns().AdjustToContents(8.0, 45.0);
    }

    private static DateTime Date(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);

    private static decimal TaxAt(Totals totals, decimal rate) => totals.Groups.Where(g => g.Rate == rate).Sum(g => g.Tax);

    private static string TaxCaseName(BillingDocument document, Company seller)
    {
        if (TaxRules.IsSmallBusinessExempt(document, seller))
            return GermanTexts.ExcelTaxSmallBusiness;
        return document.TaxCase switch
        {
            TaxCase.ReverseCharge => GermanTexts.ExcelTaxReverseCharge,
            TaxCase.IntraCommunity => GermanTexts.ExcelTaxIntraCommunity,
            TaxCase.Education => GermanTexts.ExcelTaxEducation,
            TaxCase.ThirdCountryService => GermanTexts.ExcelTaxThirdCountry,
            _ => GermanTexts.ExcelTaxNormal,
        };
    }

    private static string StatusName(DocumentStatus status) => status switch
    {
        DocumentStatus.Open => GermanTexts.ExcelStatusOpen,
        DocumentStatus.Paid => GermanTexts.ExcelStatusPaid,
        DocumentStatus.Cancelled => GermanTexts.ExcelStatusCancelled,
        _ => GermanTexts.ExcelStatusSettled,
    };
}
