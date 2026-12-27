using CommunityToolkit.Mvvm.ComponentModel;

namespace EInvoice.Core;

/// <summary>A product or service remembered from earlier invoices.</summary>
public partial class Article : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [ObservableProperty] private string name = "";
    [ObservableProperty] private string details = "";
    [ObservableProperty] private string unit = Units.Hour;
    [ObservableProperty] private decimal unitPrice;
    [ObservableProperty] private decimal vatRate = TaxRules.StandardRate;

    public override string ToString() => Name;
}
