using EInvoice.Core.Resources;
using EInvoice.Tests;

namespace EInvoice.Core.Tests;

public class ResourceTests
{
    [Fact]
    public void Every_message_is_translated_with_the_same_placeholders() => TranslationAssert.IsComplete(Messages.ResourceManager);

    [Fact]
    public void Addresses_abroad_end_with_the_German_country_name()
    {
        Assert.Equal("ÖSTERREICH", Countries.AddressLine("AT"));
        Assert.Null(Countries.AddressLine("DE"));
    }
}
