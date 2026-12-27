using System.Globalization;
using System.Windows;
using System.Windows.Data;
using EInvoice.Core;

namespace EInvoice.Desktop;

public class NumberConverter : IValueConverter
{
    /// <param name="parameter">"Price" shows at least two decimal places.</param>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not decimal number)
            return "";
        return parameter is "Price" ? German.PriceNumber(number) : German.Number(number);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        German.TryParseNumber(value as string, out var number) ? number : DependencyProperty.UnsetValue;
}

public class EuroConverter : OneWayConverter
{
    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is decimal amount ? German.Euro(amount) : "";
}

public class DateConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is DateOnly date ? German.Date(date) : "";

    public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value as string;
        if (targetType == typeof(DateOnly?) && string.IsNullOrWhiteSpace(text))
            return null;
        return German.TryParseDate(text, App.Today, out var date) ? date : DependencyProperty.UnsetValue;
    }
}

/// <summary>Hides an element if the value is null, empty or false.</summary>
public class VisibilityConverter : OneWayConverter
{
    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is null or "" or false ? Visibility.Collapsed : Visibility.Visible;
}

/// <summary>Height available for the content of a dialog: window height without title, buttons and margins.</summary>
public class DialogHeightConverter : OneWayConverter
{
    private const double ReservedHeight = 190;
    private const double MinimumHeight = 160;

    public override object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        Math.Max(MinimumHeight, (double)value - ReservedHeight);
}

public abstract class OneWayConverter : IValueConverter
{
    public abstract object Convert(object value, Type targetType, object parameter, CultureInfo culture);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
