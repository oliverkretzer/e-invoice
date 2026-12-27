using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace EInvoice.Desktop;

internal static class ElementExtensions
{
    public static void Show(this UIElement element, bool visible) =>
        element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The data item of the row a control belongs to.</summary>
    public static T Item<T>(this object sender) => (T)((FrameworkElement)sender).DataContext;

    /// <summary>The data item that was clicked, or null if the click missed all rows.</summary>
    public static T? ClickedItem<T>(this RoutedEventArgs e) where T : class => (e.OriginalSource as FrameworkElement)?.DataContext as T;

    /// <summary>Number fields only accept their input on leaving; this does it for the field that currently has the focus.</summary>
    public static void CommitFocusedField()
    {
        if (Keyboard.FocusedElement is TextBox field)
            field.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }
}
