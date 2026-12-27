using EInvoice.Desktop.Resources;
using EInvoice.Tests;

namespace EInvoice.Desktop.Tests;

public class StringsTests
{
    [Fact]
    public void Every_text_is_translated_with_the_same_placeholders() => TranslationAssert.IsComplete(Strings.ResourceManager);
}
