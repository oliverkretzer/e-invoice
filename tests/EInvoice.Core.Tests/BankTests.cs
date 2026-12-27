namespace EInvoice.Core.Tests;

public class BankTests
{
    [Theory]
    [InlineData("DE89 3704 0044 0532 0130 00", true)]
    [InlineData("DE88 3704 0044 0532 0130 00", false)]
    [InlineData("", false)]
    public void Checks_the_IBAN_checksum(string iban, bool valid) => Assert.Equal(valid, Bank.IsValidIban(iban));

    [Fact]
    public void Creates_GiroCode_content()
    {
        const string expected = "BCD\n002\n1\nSCT\nCOBADEFFXXX\nMüller Elektrotechnik\nDE89370400440532013000\nEUR320.23\n\n\nRE-1";
        Assert.Equal(expected, Bank.GiroCode(TestData.Company(), 320.23m, "RE-1"));
    }
}
