using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace EInvoice.Core;

public partial class Customer : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [ObservableProperty] private string number = "";
    [ObservableProperty] private string name = "";
    [ObservableProperty] private string contactPerson = "";
    [ObservableProperty] private string street = "";
    [ObservableProperty] private string zip = "";
    [ObservableProperty] private string city = "";
    [ObservableProperty] private string countryCode = "DE";
    [ObservableProperty] private string email = "";
    [ObservableProperty] private string phone = "";
    [ObservableProperty] private string vatId = "";
    /// <summary>Routing ID ("Leitweg-ID") of a public authority, or any other buyer reference.</summary>
    [ObservableProperty] private string buyerReference = "";
    [ObservableProperty] private string notes = "";

    [JsonIgnore]
    public string Display => string.IsNullOrWhiteSpace(City) ? Name : $"{Name}, {City}";

    public bool Matches(string query) =>
        query == "" || $"{Name} {ContactPerson} {City} {Number}".Contains(query, StringComparison.CurrentCultureIgnoreCase);

    public override string ToString() => Display;
}
