namespace EInvoice.Core;

public enum DocumentKind { Invoice, Cancellation, Quote }

public enum DocumentStatus { Draft, Open, Paid, Cancelled, Accepted, Rejected, Settled }

public enum TaxCase
{
    Normal,
    /// <summary>The customer owes the VAT (§ 13b UStG).</summary>
    ReverseCharge,
    /// <summary>VAT-exempt supply of goods to a business in another EU country.</summary>
    IntraCommunity,
    /// <summary>VAT-exempt teaching (§ 4 No. 21 UStG).</summary>
    Education,
    /// <summary>Service to a business outside the EU, not taxable in Germany (§ 3a para. 2 UStG).</summary>
    ThirdCountryService,
}

public enum OutputFormat { Pdf, Zugferd, XRechnung, Word }
