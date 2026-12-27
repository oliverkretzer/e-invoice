using System.Globalization;
using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>Transfers a proposal to a draft. All amounts and taxes are calculated by the app, never by the AI.</summary>
public static class ProposalApplier
{
    private const int MaxDays = 365;

    public static void Apply(Proposal proposal, BillingDocument draft, Company seller, IEnumerable<Customer> customers)
    {
        if (draft.IsLocked)
            throw new InvalidOperationException(Messages.AssistantCannotChangeIssued);

        if (proposal.Customer != null)
            ApplyCustomer(proposal.Customer, draft, customers);
        if (Enum.TryParse<TaxCase>(proposal.TaxCase, out var taxCase) && TaxRules.IsAllowed(taxCase, seller))
            draft.TaxCase = taxCase;
        if (proposal.Lines != null)
            ApplyLines(proposal.Lines, draft, pricesIncludeVat: TaxRules.ShowsVat(draft, seller));
        ApplyDates(proposal, draft);
        draft.Title = TextOr(proposal.Title, draft.Title);
        draft.Intro = TextOr(proposal.Intro, draft.Intro);
        draft.Closing = TextOr(proposal.Closing, draft.Closing);
    }

    private static void ApplyCustomer(ProposedCustomer proposed, BillingDocument draft, IEnumerable<Customer> customers)
    {
        if (Guid.TryParse(proposed.KnownId, out var id) && customers.FirstOrDefault(c => c.Id == id) is { } known)
        {
            if (draft.Buyer.Id != id)
                draft.Buyer = Json.Clone(known);
        }
        else if (!string.IsNullOrWhiteSpace(proposed.Name) && !TextFormat.SameText(proposed.Name, draft.Buyer.Name))
        {
            draft.Buyer = new Customer();
        }

        var buyer = draft.Buyer;
        buyer.Name = TextOr(proposed.Name, buyer.Name);
        buyer.ContactPerson = TextOr(proposed.ContactPerson, buyer.ContactPerson);
        buyer.Street = TextOr(proposed.Street, buyer.Street);
        buyer.Zip = TextOr(proposed.Zip, buyer.Zip);
        buyer.City = TextOr(proposed.City, buyer.City);
        buyer.Email = TextOr(proposed.Email, buyer.Email);
        buyer.VatId = TextOr(proposed.VatId, buyer.VatId);
        if (proposed.CountryCode is { Length: 2 } countryCode)
            buyer.CountryCode = countryCode.ToUpperInvariant();
    }

    private static void ApplyLines(List<ProposedLine> lines, BillingDocument draft, bool pricesIncludeVat)
    {
        draft.Lines.Clear();
        foreach (var line in lines)
        {
            var vatRate = line.VatRate is { } rate && TaxRules.Rates.Contains(rate) ? rate : TaxRules.StandardRate;
            var unitPrice = line.PriceIsGross && pricesIncludeVat ? Math.Round(line.UnitPrice / (1 + vatRate / 100m), 4) : line.UnitPrice;
            draft.Lines.Add(new DocumentLine
            {
                Name = line.Name.Trim(),
                Details = line.Details?.Trim() ?? "",
                Quantity = line.Quantity,
                Unit = line.Unit != null && Units.All.Contains(line.Unit) ? line.Unit : Units.Piece,
                UnitPrice = unitPrice,
                VatRate = vatRate,
                DiscountPercent = line.DiscountPercent ?? 0,
            });
        }
    }

    private static void ApplyDates(Proposal proposal, BillingDocument draft)
    {
        if (ParseDate(proposal.IssueDate) is { } issueDate)
            draft.IssueDate = issueDate;
        if (ParseDate(proposal.ServiceFrom) is { } from)
        {
            draft.ServiceFrom = from;
            draft.ServiceTo = ParseDate(proposal.ServiceTo) is { } to && to > from ? to : null;
        }
        if (proposal.Days is >= 0 and <= MaxDays)
            draft.Days = proposal.Days.Value;
    }

    private static string TextOr(string? text, string fallback) => string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();

    private static DateOnly? ParseDate(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
