namespace EInvoice.Core;

public class TimeEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Quantity { get; set; }
    /// <summary>Times of day such as "8:00–9:30", if entered that way.</summary>
    public string Span { get; set; } = "";
    public string Note { get; set; } = "";
    /// <summary>The invoice containing these hours. Only counts while that invoice exists and is not cancelled.</summary>
    public Guid? DocId { get; set; }
    /// <summary>Rate at the time of billing, so later changes to the job do not distort old amounts.</summary>
    public decimal? BilledRate { get; set; }
}
