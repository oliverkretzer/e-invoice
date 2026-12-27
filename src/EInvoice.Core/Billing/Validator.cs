using System.Text.RegularExpressions;
using EInvoice.Core.Resources;

namespace EInvoice.Core;

/// <summary>A problem found in a company or document. Blocking issues prevent issuing, all others are just hints.</summary>
public record Issue(string Field, string Message, bool Blocking = true)
{
    /// <summary>Prefix of all fields that belong to the customer.</summary>
    public const string BuyerPrefix = "Buyer.";
    public const string LinesField = "Lines";
}

public static partial class Validator
{
    public static List<Issue> Company(Company company)
    {
        var issues = new List<Issue>();
        Require(issues, company.Name, "Name", Messages.CompanyNameMissing);
        Require(issues, company.Street, "Street", Messages.CompanyStreetMissing);
        Require(issues, company.Zip, "Zip", Messages.CompanyZipMissing);
        Require(issues, company.City, "City", Messages.CompanyCityMissing);
        Require(issues, company.TaxNumber + company.VatId, "TaxNumber", Messages.CompanyTaxNumberMissing);
        if (company.VatId != "" && !IsVatId(company.VatId))
            issues.Add(new("VatId", Messages.CompanyVatIdInvalid));
        if (company.Iban != "" && !Bank.IsValidIban(company.Iban))
            issues.Add(new("Iban", Messages.IbanInvalid));
        if (!NumberPattern.IsValid(company.InvoicePattern))
            issues.Add(new("InvoicePattern", Messages.InvoicePatternInvalid));
        if (!NumberPattern.IsValid(company.QuotePattern))
            issues.Add(new("QuotePattern", Messages.QuotePatternInvalid));
        return issues;
    }

    public static List<Issue> Document(BillingDocument document, Company seller, OutputFormat format)
    {
        var issues = Company(seller);
        CheckBuyer(issues, document.Buyer);
        CheckLines(issues, [.. document.FilledLines]);
        CheckDates(issues, document);
        if (document.TaxCase != TaxCase.Normal)
            CheckTaxCase(issues, document, seller);
        if (document.Kind != DocumentKind.Quote)
            CheckFormat(issues, document.Buyer, seller, format);
        return issues;
    }

    public static bool IsVatId(string vatId)
    {
        vatId = CleanVatId(vatId);
        return vatId.StartsWith("DE", StringComparison.Ordinal) ? GermanVatId().IsMatch(vatId) : ForeignVatId().IsMatch(vatId);
    }

    public static string CleanVatId(string vatId) => VatIdSeparators().Replace(vatId, "").ToUpperInvariant();

    private static void Require(List<Issue> issues, string value, string field, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
            issues.Add(new(field, message));
    }

    private static void CheckBuyer(List<Issue> issues, Customer buyer)
    {
        Require(issues, buyer.Name, "Buyer.Name", Messages.BuyerNameMissing);
        Require(issues, buyer.Street, "Buyer.Street", Messages.BuyerStreetMissing);
        Require(issues, buyer.Zip, "Buyer.Zip", Messages.BuyerZipMissing);
        Require(issues, buyer.City, "Buyer.City", Messages.BuyerCityMissing);
        if (buyer.VatId != "" && !IsVatId(buyer.VatId))
            issues.Add(new("Buyer.VatId", Messages.BuyerVatIdInvalid));
    }

    private static void CheckLines(List<Issue> issues, List<DocumentLine> lines)
    {
        if (lines.Count == 0)
            issues.Add(new(Issue.LinesField, Messages.LinesMissing));
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            void Add(string message, bool blocking = true) => issues.Add(new(Issue.LinesField, Messages.LineIssue.With(i + 1, message), blocking));

            if (string.IsNullOrWhiteSpace(line.Name))
                Add(Messages.LineNameMissing);
            if (line.Quantity == 0)
                Add(Messages.LineQuantityZero);
            if (line.UnitPrice < 0)
                Add(Messages.LinePriceNegative);
            if (line.DiscountPercent is < 0 or > 100)
                Add(Messages.LineDiscountInvalid);
            if (line.UnitPrice == 0)
                Add(Messages.LinePriceZero, blocking: false);
        }
    }

    private static void CheckDates(List<Issue> issues, BillingDocument document)
    {
        if (document.ServiceTo < document.ServiceFrom)
            issues.Add(new("ServiceTo", Messages.ServicePeriodInvalid));
        if (document.Days < 0)
            issues.Add(new("Days", Messages.PaymentTermNegative));
        if (document.IssueDate > DateOnly.FromDateTime(DateTime.Today))
            issues.Add(new("IssueDate", Messages.IssueDateInFuture, Blocking: false));
    }

    private static void CheckTaxCase(List<Issue> issues, BillingDocument document, Company seller)
    {
        if (!TaxRules.IsAllowed(document.TaxCase, seller))
            issues.Add(new("TaxCase", Messages.TaxCaseSmallBusiness));
        if (document.TaxCase is TaxCase.ReverseCharge or TaxCase.IntraCommunity)
        {
            Require(issues, seller.VatId, "Company.VatId", Messages.TaxCaseNeedsOwnVatId);
            Require(issues, document.Buyer.VatId, "Buyer.VatId", Messages.TaxCaseNeedsBuyerVatId);
        }
        var country = document.Buyer.CountryCode;
        if (document.TaxCase == TaxCase.IntraCommunity && (country == "DE" || !Countries.IsInEu(country)))
            issues.Add(new("Buyer.CountryCode", Messages.IntraCommunityNeedsForeignBuyer));
        if (document.TaxCase == TaxCase.ThirdCountryService && Countries.IsInEu(country))
            issues.Add(new("Buyer.CountryCode", Messages.ThirdCountryNeedsBuyerOutsideEu));
    }

    private static void CheckFormat(List<Issue> issues, Customer buyer, Company seller, OutputFormat format)
    {
        bool structured = format is OutputFormat.Zugferd or OutputFormat.XRechnung;
        if (string.IsNullOrWhiteSpace(seller.Iban))
            issues.Add(new("Company.Iban", structured ? Messages.EInvoiceNeedsIban : Messages.IbanRecommended, structured));
        if (format != OutputFormat.XRechnung)
            return;
        Require(issues, seller.Phone, "Company.Phone", Messages.XRechnungNeedsPhone);
        Require(issues, seller.Email, "Company.Email", Messages.XRechnungNeedsEmail);
        Require(issues, buyer.Email + buyer.BuyerReference, "Buyer.Email", Messages.XRechnungNeedsBuyerAddress);
    }

    [GeneratedRegex(@"^DE\d{9}$")]
    private static partial Regex GermanVatId();

    [GeneratedRegex(@"^[A-Z]{2}[A-Z0-9+*]{2,12}$")]
    private static partial Regex ForeignVatId();

    [GeneratedRegex(@"[\s.\-]")]
    private static partial Regex VatIdSeparators();
}
