using EInvoice.Core.Resources;
using s2industries.ZUGFeRD;

namespace EInvoice.Core;

/// <summary>Creates the structured invoice as CII XML, either as XRechnung or as ZUGFeRD profile EN 16931.</summary>
public static class EInvoiceXml
{
    private const string PeppolBusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";

    public static byte[] Create(BillingDocument document, Company seller, OutputFormat format)
    {
        var invoice = InvoiceDescriptor.CreateInvoice(DocumentTexts.Number(document), ToDateTime(document.IssueDate), CurrencyCodes.EUR);
        invoice.Type = document.Kind == DocumentKind.Cancellation ? InvoiceType.Correction : InvoiceType.Invoice;
        invoice.ReferenceOrderNo = NullIfBlank(document.Buyer.BuyerReference) ?? document.Buyer.Number;
        invoice.OrderNo = NullIfBlank(document.OrderNumber);
        if (format == OutputFormat.XRechnung)
            invoice.BusinessProcess = PeppolBusinessProcess;

        // EN 16931 forbids VAT IDs on invoices outside the scope of VAT (BR-O-02). The PDF still shows them.
        bool showsVatIds = document.TaxCase != TaxCase.ThirdCountryService;
        AddSeller(invoice, seller, showsVatIds);
        AddBuyer(invoice, document.Buyer, showsVatIds);
        AddDelivery(invoice, document);
        AddReferencesAndNotes(invoice, document, seller);
        AddLines(invoice, document, seller);
        AddTotals(invoice, document, seller);
        AddPayment(invoice, document, seller);

        using var stream = new MemoryStream();
        var profile = format == OutputFormat.XRechnung ? Profile.XRechnung : Profile.Comfort;
        invoice.Save(stream, ZUGFeRDVersion.Version23, profile, ZUGFeRDFormats.CII);
        return stream.ToArray();
    }

    private static void AddSeller(InvoiceDescriptor invoice, Company seller, bool showsVatId)
    {
        var vatId = showsVatId ? NullIfBlank(seller.VatId) : null;
        var taxNumber = NullIfBlank(seller.TaxNumber);
        var email = NullIfBlank(seller.Email);

        // Without a VAT ID, EN 16931 (BR-CO-26) requires another seller identifier
        invoice.SetSeller(seller.Name.Trim(), seller.Zip.Trim(), seller.City.Trim(), seller.Street.Trim(), Country(seller.CountryCode),
            id: vatId == null ? taxNumber ?? NullIfBlank(seller.VatId) : null);
        invoice.SetSellerContact(seller.Signatory().Trim(), null, email, NullIfBlank(seller.Phone));
        if (email != null)
            invoice.SetSellerElectronicAddress(email, ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
        if (vatId != null)
            invoice.AddSellerTaxRegistration(Validator.CleanVatId(vatId), TaxRegistrationSchemeID.VA);
        if (taxNumber != null)
            invoice.AddSellerTaxRegistration(taxNumber, TaxRegistrationSchemeID.FC);
    }

    private static void AddBuyer(InvoiceDescriptor invoice, Customer buyer, bool showsVatId)
    {
        var email = NullIfBlank(buyer.Email);
        invoice.SetBuyer(buyer.Name.Trim(), buyer.Zip.Trim(), buyer.City.Trim(), buyer.Street.Trim(), Country(buyer.CountryCode),
            id: NullIfBlank(buyer.Number));
        if (NullIfBlank(buyer.ContactPerson) is { } contact)
            invoice.SetBuyerContact(contact, null, email, NullIfBlank(buyer.Phone));
        if (showsVatId && NullIfBlank(buyer.VatId) is { } vatId)
            invoice.AddBuyerTaxRegistration(Validator.CleanVatId(vatId), TaxRegistrationSchemeID.VA);
        if (email != null)
            invoice.SetBuyerElectronicAddress(email, ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
        else if (NullIfBlank(buyer.BuyerReference) is { } reference)
            invoice.SetBuyerElectronicAddress(reference, ElectronicAddressSchemeIdentifiers.LeitwegId);
    }

    private static void AddDelivery(InvoiceDescriptor invoice, BillingDocument document)
    {
        invoice.ActualDeliveryDate = ToDateTime(document.ServiceTo ?? document.ServiceFrom);
        if (document.ServicePeriodEnd is { } end)
            invoice.SetBillingPeriod(ToDateTime(document.ServiceFrom), ToDateTime(end));
        if (document.TaxCase == TaxCase.IntraCommunity)
        {
            var buyer = document.Buyer;
            invoice.ShipTo = new Party
            {
                Name = buyer.Name.Trim(),
                Street = buyer.Street.Trim(),
                Postcode = buyer.Zip.Trim(),
                City = buyer.City.Trim(),
                Country = Country(buyer.CountryCode),
            };
        }
    }

    private static void AddReferencesAndNotes(InvoiceDescriptor invoice, BillingDocument document, Company seller)
    {
        if (document.CancelsNumber != null)
            invoice.AddInvoiceReferencedDocument(document.CancelsNumber, document.CancelsDate is { } date ? ToDateTime(date) : null);
        foreach (var note in new[] { document.Title, document.Intro, TaxRules.Note(document, seller), document.Closing })
        {
            if (NullIfBlank(note) is { } text)
                invoice.AddNote(text);
        }
    }

    private static void AddLines(InvoiceDescriptor invoice, BillingDocument document, Company seller)
    {
        int position = 0;
        foreach (var line in document.FilledLines)
        {
            var (category, rate) = TaxRules.For(line, document, seller);
            var item = invoice.AddTradeLineItem((++position).ToString(), line.Name.Trim(), line.UnitPrice, Unit(line.Unit),
                description: NullIfBlank(line.Details), billedQuantity: line.Quantity, lineTotalAmount: line.Net,
                taxType: TaxTypes.VAT, categoryCode: Category(category), taxPercent: rate);
            if (line.Discount > 0)
                item.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, line.AmountBeforeDiscount, line.Discount, line.DiscountPercent, GermanTexts.Discount);
            else if (line.Discount < 0) // Cancellation: the discount is taken back
                item.AddSpecifiedTradeCharge(CurrencyCodes.EUR, null, -line.Discount, GermanTexts.DiscountReversal);
        }
    }

    private static void AddTotals(InvoiceDescriptor invoice, BillingDocument document, Company seller)
    {
        var totals = TaxRules.Calculate(document, seller);
        var exemptionReason = TaxRules.Note(document, seller);
        TaxExemptionReasonCodes? exemptionCode = seller.SmallBusiness ? null : document.TaxCase switch
        {
            TaxCase.ReverseCharge => TaxExemptionReasonCodes.VATEX_EU_AE,
            TaxCase.IntraCommunity => TaxExemptionReasonCodes.VATEX_EU_IC,
            TaxCase.ThirdCountryService => TaxExemptionReasonCodes.VATEX_EU_O,
            _ => null,
        };
        foreach (var group in totals.Groups)
        {
            // The note only exists if the whole document is exempt
            invoice.AddApplicableTradeTax(group.Basis, group.Rate, group.Tax, TaxTypes.VAT, Category(group.Category),
                exemptionReasonCode: exemptionCode, exemptionReason: exemptionReason);
        }
        invoice.SetTotals(
            lineTotalAmount: totals.Net,
            chargeTotalAmount: 0,
            allowanceTotalAmount: 0,
            taxBasisAmount: totals.Net,
            taxTotalAmount: totals.Tax,
            grandTotalAmount: totals.Gross,
            totalPrepaidAmount: 0,
            duePayableAmount: totals.Gross);
    }

    private static void AddPayment(InvoiceDescriptor invoice, BillingDocument document, Company seller)
    {
        invoice.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer, GermanTexts.BankTransfer);
        invoice.AddCreditorFinancialAccount(Bank.Clean(seller.Iban), NullIfBlank(Bank.Clean(seller.Bic)), name: seller.Name.Trim());
        invoice.PaymentReference = document.Number;
        invoice.AddTradePaymentTerms(DocumentTexts.PaymentTerms(document), ToDateTime(document.DueDate));
    }

    private static DateTime ToDateTime(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);
    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    private static TaxCategoryCodes Category(TaxCategory category) => Enum.Parse<TaxCategoryCodes>(category.ToString());
    private static QuantityCodes Unit(string unit) => Enum.Parse<QuantityCodes>(Units.Code(unit));
    private static CountryCodes Country(string code) =>
        Enum.TryParse<CountryCodes>(code.Trim(), ignoreCase: true, out var country) ? country : CountryCodes.DE;
}
