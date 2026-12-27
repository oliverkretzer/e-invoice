using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop;

/// <summary>Label of a document's status and the key of the brush it is shown in.</summary>
public record StatusDisplay(string Text, string Brush)
{
    public static StatusDisplay For(BillingDocument document)
    {
        if (document.IsOverdue(App.Today))
            return new(Strings.StatusOverdue, "Bad");
        return document.Status switch
        {
            DocumentStatus.Draft => new(Strings.StatusDraft, "Warn"),
            DocumentStatus.Open when IsExpiredQuote(document) => new(Strings.StatusExpired, "Warn"),
            DocumentStatus.Open => new(Strings.StatusOpen, "Accent"),
            DocumentStatus.Paid => new(Strings.StatusPaid, "Good"),
            DocumentStatus.Accepted => new(Strings.StatusAccepted, "Good"),
            DocumentStatus.Rejected => new(Strings.StatusRejected, "Bad"),
            DocumentStatus.Cancelled => new(Strings.StatusCancelled, "SoftInk"),
            _ => new(Strings.StatusCancellation, "SoftInk"),
        };
    }

    private static bool IsExpiredQuote(BillingDocument document) =>
        document.Kind == DocumentKind.Quote && document.DueDate < App.Today;
}
