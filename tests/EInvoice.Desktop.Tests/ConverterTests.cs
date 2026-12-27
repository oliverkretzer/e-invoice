using System.Globalization;
using System.Windows;

namespace EInvoice.Desktop.Tests;

public class ConverterTests
{
    private static readonly NumberConverter Number = new();
    private static readonly DateConverter Date = new();

    [Fact]
    public void Numbers_use_the_German_format_in_both_directions()
    {
        Assert.Equal("1.234,50", Number.Convert(1234.5m, typeof(string), "Price", CultureInfo.InvariantCulture));
        Assert.Equal(1234.5m, Number.ConvertBack("1.234,50", typeof(decimal), "Price", CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Invalid_input_does_not_change_the_value()
    {
        Assert.Same(DependencyProperty.UnsetValue, Number.ConvertBack("abc", typeof(decimal), "", CultureInfo.InvariantCulture));
        Assert.Same(DependencyProperty.UnsetValue, Date.ConvertBack("abc", typeof(DateOnly?), "", CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Only_optional_dates_can_be_cleared()
    {
        Assert.Null(Date.ConvertBack("", typeof(DateOnly?), "", CultureInfo.InvariantCulture));
        Assert.Same(DependencyProperty.UnsetValue, Date.ConvertBack("", typeof(DateOnly), "", CultureInfo.InvariantCulture));
    }
}
