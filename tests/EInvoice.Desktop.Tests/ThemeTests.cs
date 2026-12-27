using EInvoice.Desktop.Theming;

namespace EInvoice.Desktop.Tests;

public class ThemeTests
{
    [Theory]
    [InlineData("#2456B8")]
    [InlineData("#2456b8")]
    public void Hex_values_are_colors(string text) => Assert.True(Theme.IsColor(text));

    /// <summary>WPF would load the profile of a ContextColor from any address, including network shares.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("Red")]
    [InlineData("#2456B")]
    [InlineData("#2456B8\n")]
    [InlineData(@"ContextColor \\example.com\share\profile.icc 1.0,0.5,0.5,0.5")]
    public void Everything_else_is_rejected(string text)
    {
        Assert.False(Theme.IsColor(text));
        Assert.Throws<FormatException>(() => Theme.ParseColor(text));
    }
}
