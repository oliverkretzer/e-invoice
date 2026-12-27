namespace EInvoice.Core;

/// <summary>Money that arrived for an invoice, or was paid back because it was cancelled.</summary>
/// <param name="Date">The day of the payment.</param>
/// <param name="Document">The paid invoice, or the cancellation with its negative amounts.</param>
public record Payment(DateOnly Date, BillingDocument Document);

public static class Payments
{
    /// <summary>
    /// All payments, oldest first. The app does not know when money was paid back,
    /// so cancelling a paid invoice counts as a refund on the day of the cancellation.
    /// </summary>
    public static List<Payment> Of(IReadOnlyCollection<BillingDocument> documents)
    {
        var cancellations = documents
            .Where(d => d is { Kind: DocumentKind.Cancellation, CancelsNumber: not null })
            .ToDictionary(d => d.CancelsNumber!);
        var payments = new List<Payment>();
        foreach (var invoice in documents.Where(d => d.Kind == DocumentKind.Invoice))
        {
            if (invoice.PaidOn is not { } paidOn)
                continue;
            payments.Add(new(paidOn, invoice));
            if (invoice.Number != null && cancellations.TryGetValue(invoice.Number, out var cancellation))
                payments.Add(new(cancellation.IssueDate > paidOn ? cancellation.IssueDate : paidOn, cancellation));
        }
        return [.. payments.OrderBy(p => p.Date).ThenBy(p => p.Document.Number)];
    }
}
