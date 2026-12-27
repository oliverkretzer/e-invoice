namespace EInvoice.Core;

/// <summary>What the AI suggests. Missing fields leave the draft unchanged.</summary>
/// <remarks>Serialized with snake case names, see <see cref="GeminiAssistant"/>.</remarks>
public class Proposal
{
    public string Reply { get; set; } = "";
    public ProposedCustomer? Customer { get; set; }
    public List<ProposedLine>? Lines { get; set; }
    public string? IssueDate { get; set; }
    public string? ServiceFrom { get; set; }
    public string? ServiceTo { get; set; }
    public int? Days { get; set; }
    public string? TaxCase { get; set; }
    public string? Title { get; set; }
    public string? Intro { get; set; }
    public string? Closing { get; set; }
}

public class ProposedCustomer
{
    /// <summary>ID of an existing customer the AI recognized.</summary>
    public string? KnownId { get; set; }
    public string? Name { get; set; }
    public string? ContactPerson { get; set; }
    public string? Street { get; set; }
    public string? Zip { get; set; }
    public string? City { get; set; }
    public string? CountryCode { get; set; }
    public string? Email { get; set; }
    public string? VatId { get; set; }
}

public class ProposedLine
{
    public string Name { get; set; } = "";
    public string? Details { get; set; }
    public decimal Quantity { get; set; } = 1;
    public string? Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public bool PriceIsGross { get; set; }
    public decimal? VatRate { get; set; }
    public decimal? DiscountPercent { get; set; }
}
