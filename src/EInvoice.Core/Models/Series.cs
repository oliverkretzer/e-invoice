using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace EInvoice.Core;

/// <summary>A recurring invoice.</summary>
public partial class Series : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [ObservableProperty] private string name = "";
    [ObservableProperty] private int intervalMonths = 1;
    [ObservableProperty] private DateOnly start = DateOnly.FromDateTime(DateTime.Today);
    [ObservableProperty] private DateOnly? end;
    [ObservableProperty] private bool active = true;
    /// <summary>Number of invoices created or skipped so far.</summary>
    public int Created { get; set; }
    public BillingDocument Template { get; set; } = new();

    [JsonIgnore] public DateOnly Next => Occurrence(Created);
    [JsonIgnore] public bool HasEnded => End < Next;

    /// <summary>Counted from the start date so that the 31st does not permanently slip to the 28th.</summary>
    public DateOnly Occurrence(int index) => Start.AddMonths(index * IntervalMonths);
}
