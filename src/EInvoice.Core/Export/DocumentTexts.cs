using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>Phrases that appear on a document regardless of its file format.</summary>
public static class DocumentTexts
{
    public static string Title(BillingDocument document) => document.Kind switch
    {
        DocumentKind.Quote => GermanTexts.TitleQuote,
        DocumentKind.Cancellation => GermanTexts.TitleCancellation,
        _ => GermanTexts.TitleInvoice,
    };

    public static string Title(Reminder reminder) => reminder.Level switch
    {
        1 => GermanTexts.TitleFirstReminder,
        2 => GermanTexts.TitleSecondReminder,
        _ => GermanTexts.TitleLastReminder,
    };

    public static string Number(BillingDocument document) => document.Number ?? GermanTexts.Draft;

    public static string Salutation(Customer buyer) =>
        TextFormat.JoinFilled(" ", GermanTexts.Salutation, buyer.ContactPerson) + ",";

    public static string PaymentTerms(BillingDocument document)
    {
        if (document.Kind == DocumentKind.Cancellation)
            return GermanTexts.PaymentOffset;
        return document.Days == 0 ? GermanTexts.PaymentImmediately : GermanTexts.PaymentUntil.With(German.Date(document.DueDate));
    }

    public static string QuoteValidity(BillingDocument document) => GermanTexts.QuoteValidUntil.With(German.Date(document.DueDate));

    /// <summary>Body of the e-mail that accompanies the document.</summary>
    public static string MailBody(BillingDocument document, Company seller)
    {
        var text = document.Kind == DocumentKind.Quote ? GermanTexts.MailBodyQuote : GermanTexts.MailBodyInvoice;
        var signature = $"{GermanTexts.Regards}\r\n{seller.Signatory()}";
        return text.With(Salutation(document.Buyer), $"{Title(document)} {document.Number}", signature);
    }

    /// <summary>Name, contact person, street, city and, for customers abroad, the country.</summary>
    public static IEnumerable<string> AddressLines(Customer buyer) =>
        new[] { buyer.Name, buyer.ContactPerson, buyer.Street, $"{buyer.Zip} {buyer.City}", Countries.AddressLine(buyer.CountryCode) }
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line!.Trim());

    /// <summary>Puts the label in front of the value, or returns "" if there is no value.</summary>
    public static string Labeled(string label, string value) => string.IsNullOrWhiteSpace(value) ? "" : $"{label} {value}";
}
