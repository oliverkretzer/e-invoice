namespace EInvoice.Core.Tests;

/// <summary>Fictional companies and documents shared by the tests.</summary>
internal static class TestData
{
    private const string OnePixelPng =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    public static Company Company(bool smallBusiness = false) => new()
    {
        Name = "Müller Elektrotechnik",
        Owner = "Erika Müller",
        Street = "Werkstraße 5",
        Zip = "50667",
        City = "Köln",
        Phone = "+49 221 1234567",
        Email = "info@example.de",
        TaxNumber = "214/5678/1234",
        VatId = smallBusiness ? "" : "DE123456789",
        Iban = "DE89 3704 0044 0532 0130 00",
        Bic = "COBADEFFXXX",
        BankName = "Commerzbank",
        SmallBusiness = smallBusiness,
        Logo = Convert.FromBase64String(OnePixelPng),
    };

    public static Customer Buyer() => new()
    {
        Name = "Bäckerei Schmidt GmbH",
        ContactPerson = "Jens Schmidt",
        Street = "Marktplatz 1",
        Zip = "53111",
        City = "Bonn",
        Email = "rechnung@example.com",
    };

    /// <summary>Three lines with a discount, a fractional price and both VAT rates. Total: 320.23 €.</summary>
    public static void AddSampleLines(BillingDocument document)
    {
        document.Lines.Add(new() { Name = "Elektroinstallation", Quantity = 3.5m, UnitPrice = 65m, DiscountPercent = 10 });
        document.Lines.Add(new() { Name = "NYM-J 3x1,5", Details = "Ring 50 m", Unit = "m", Quantity = 50, UnitPrice = 0.8375m });
        document.Lines.Add(new() { Name = "Fachbuch", Unit = Units.Piece, UnitPrice = 24.99m, VatRate = 7 });
    }
}
