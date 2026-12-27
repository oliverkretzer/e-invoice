using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace EInvoice.Core;

public record Reminder(int Level, DateOnly Date, DateOnly DueDate, decimal Fee);

/// <summary>An invoice, a quote or a cancellation invoice. Editable while it is a draft, locked once issued.</summary>
public partial class BillingDocument : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DocumentKind Kind { get; set; }
    [ObservableProperty] private DocumentStatus status = DocumentStatus.Draft;
    [ObservableProperty] private string? number;
    [ObservableProperty] private DateOnly issueDate = DateOnly.FromDateTime(DateTime.Today);
    [ObservableProperty] private DateOnly serviceFrom = DateOnly.FromDateTime(DateTime.Today);
    /// <summary>Only set if the service was provided over a period.</summary>
    [ObservableProperty] private DateOnly? serviceTo;
    /// <summary>Payment term in days; for quotes the number of days the quote is valid.</summary>
    [ObservableProperty] private int days = 14;
    /// <summary>The customer's purchase order for this invoice.</summary>
    [ObservableProperty] private string orderNumber = "";
    [ObservableProperty] private string title = "";
    [ObservableProperty] private string intro = "";
    [ObservableProperty] private string closing = "";
    [ObservableProperty] private TaxCase taxCase;
    [ObservableProperty] private OutputFormat format = OutputFormat.Zugferd;
    [ObservableProperty] private Customer buyer = new();
    /// <summary>Snapshot of the company at the time of issue.</summary>
    public Company? Seller { get; set; }
    public ObservableCollection<DocumentLine> Lines { get; set; } = [];
    public string? CancelsNumber { get; set; }
    public DateOnly? CancelsDate { get; set; }
    public string? CancelledByNumber { get; set; }
    public DateOnly? PaidOn { get; set; }
    public List<Reminder> Reminders { get; set; } = [];

    [JsonIgnore] public DateOnly DueDate => IssueDate.AddDays(Days);
    [JsonIgnore] public bool IsLocked => Status != DocumentStatus.Draft;
    [JsonIgnore] public IEnumerable<DocumentLine> FilledLines => Lines.Where(l => !l.IsEmpty);

    /// <summary>End of the service period, or null if the service was provided on a single day.</summary>
    [JsonIgnore] public DateOnly? ServicePeriodEnd => ServiceTo is { } to && to != ServiceFrom ? to : null;

    public bool IsOverdue(DateOnly today) =>
        Kind == DocumentKind.Invoice && Status == DocumentStatus.Open && DueDate < today;
}
