using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace EInvoice.Core;

public partial class DocumentLine : ObservableObject
{
    [ObservableProperty] private string name = "";
    [ObservableProperty] private string details = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Net))] private decimal quantity = 1;
    [ObservableProperty] private string unit = Units.Hour;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Net))] private decimal unitPrice;
    [ObservableProperty] private decimal vatRate = TaxRules.StandardRate;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Net))] private decimal discountPercent;

    [JsonIgnore] public decimal AmountBeforeDiscount => Money.Round(Quantity * UnitPrice);
    [JsonIgnore] public decimal Discount => Money.Round(AmountBeforeDiscount * DiscountPercent / 100m);
    [JsonIgnore] public decimal Net => AmountBeforeDiscount - Discount;
    [JsonIgnore] public bool IsEmpty => string.IsNullOrWhiteSpace(Name) && UnitPrice == 0;
}
