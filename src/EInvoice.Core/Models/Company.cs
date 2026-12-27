using CommunityToolkit.Mvvm.ComponentModel;
using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>The user's own company, i.e. the seller on every invoice.</summary>
public partial class Company : ObservableObject
{
    public const string DefaultAccentColor = "#2456B8";

    [ObservableProperty] private string name = "";
    /// <summary>Line below the name, e.g. "Software development". Kept apart from the name so the account holder stays correct.</summary>
    [ObservableProperty] private string tagline = "";
    [ObservableProperty] private string owner = "";
    [ObservableProperty] private string street = "";
    [ObservableProperty] private string zip = "";
    [ObservableProperty] private string city = "";
    [ObservableProperty] private string countryCode = "DE";
    [ObservableProperty] private string phone = "";
    [ObservableProperty] private string email = "";
    [ObservableProperty] private string website = "";
    [ObservableProperty] private string taxNumber = "";
    [ObservableProperty] private string vatId = "";
    /// <summary>Entry in the commercial register, if there is one.</summary>
    [ObservableProperty] private string register = "";
    [ObservableProperty] private string bankName = "";
    [ObservableProperty] private string iban = "";
    [ObservableProperty] private string bic = "";
    [ObservableProperty] private byte[]? logo;
    [ObservableProperty] private string accentColor = DefaultAccentColor;
    /// <summary>Small business that does not charge VAT (§ 19 UStG).</summary>
    [ObservableProperty] private bool smallBusiness;
    /// <summary>New documents and jobs start as VAT-exempt teaching (§ 4 No. 21 UStG).</summary>
    [ObservableProperty] private bool taxFreeTeaching;
    [ObservableProperty] private int paymentDays = 14;
    [ObservableProperty] private int quoteValidDays = 30;
    [ObservableProperty] private string invoicePattern = "RE-{YYYY}-{NNNN}";
    [ObservableProperty] private string quotePattern = "AN-{YYYY}-{NNNN}";
    [ObservableProperty] private string defaultIntro = GermanTexts.InvoiceIntro;
    [ObservableProperty] private string defaultClosing = "";
    [ObservableProperty] private bool showQrCode = true;
    [ObservableProperty] private OutputFormat defaultFormat = OutputFormat.Zugferd;

    /// <summary>The person who signs letters: the owner, or the company itself if no owner is given.</summary>
    public string Signatory() => string.IsNullOrWhiteSpace(Owner) ? Name : Owner;
}
