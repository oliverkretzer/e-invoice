using ClosedXML.Excel;
using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>Exports the invoice list including all lines, e.g. for the tax advisor.</summary>
public static class ExcelExporter
{
    private const string DateFormat = "dd.mm.yyyy";
    private const string EuroFormat = "#,##0.00 €";

    /// <summary>A column with its heading, cell value and optional number format.</summary>
    private record Column<T>(string Heading, Func<T, XLCellValue> Value, string? Format = null);

    private record InvoiceRow(BillingDocument Document, Company Seller, Totals Totals);

    private record LineRow(InvoiceRow Invoice, DocumentLine Line);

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

    public static byte[] Export(IEnumerable<BillingDocument> documents, Company currentCompany)
    {
        var invoices = documents
            .Where(d => d.Number != null && d.Kind != DocumentKind.Quote)
            .OrderBy(d => d.IssueDate)
            .ThenBy(d => d.Number)
            .Select(d => (Document: d, Seller: d.Seller ?? currentCompany))
            .Select(x => new InvoiceRow(x.Document, x.Seller, TaxRules.Calculate(x.Document, x.Seller)))
            .ToList();
        var lines = invoices.SelectMany(i => i.Document.FilledLines.Select(l => new LineRow(i, l)));

        using var workbook = new XLWorkbook();
        FillSheet(workbook.AddWorksheet(GermanTexts.ExcelInvoicesSheet), InvoiceColumns, invoices);
        FillSheet(workbook.AddWorksheet(GermanTexts.ExcelLinesSheet), LineColumns, lines);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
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
