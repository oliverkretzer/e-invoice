using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Controls;

/// <summary>Date field: type a date (also short like "3.1.") or pick it from the calendar.</summary>
public class DateBox : Grid
{
    private const string CalendarIcon = "\uE787";

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(DateOnly?), typeof(DateBox),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public DateBox()
    {
        var text = new TextBox { Padding = new Thickness(10, 7, 34, 5) };
        text.SetBinding(TextBox.TextProperty, new Binding(nameof(Value))
        {
            Source = this,
            Converter = new DateConverter(),
            UpdateSourceTrigger = UpdateSourceTrigger.LostFocus,
        });
        text.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
                text.GetBindingExpression(TextBox.TextProperty).UpdateSource();
        };

        var calendar = new Calendar();
        var popup = PopupFrame.Create(this, calendar);
        calendar.SelectedDatesChanged += (_, _) =>
        {
            if (!popup.IsOpen || calendar.SelectedDate is not { } date)
                return;
            Value = DateOnly.FromDateTime(date);
            popup.IsOpen = false;
            Mouse.Capture(null); // The calendar would otherwise swallow the next click
        };

        var open = new Button
        {
            Content = CalendarIcon,
            Width = 28,
            Height = 28,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 0, 3, 0),
            ToolTip = Strings.OpenCalendar,
            IsTabStop = false,
        };
        open.SetResourceReference(StyleProperty, "Bare");
        AutomationProperties.SetName(open, Strings.OpenCalendar);
        open.Click += (_, _) =>
        {
            calendar.SelectedDate = Value?.ToDateTime(TimeOnly.MinValue);
            calendar.DisplayDate = calendar.SelectedDate ?? DateTime.Today;
            popup.IsOpen = true;
        };

        Children.Add(text);
        Children.Add(open);
        Children.Add(popup);
    }

    public DateOnly? Value
    {
        get => (DateOnly?)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }
}
