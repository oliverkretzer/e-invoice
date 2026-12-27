using System.Windows;
using System.Windows.Controls;

namespace EInvoice.Desktop.Controls;

/// <summary>Labeled fields below each other as the content of a dialog, with room for an error message.</summary>
public class DialogForm : StackPanel
{
    private readonly TextBlock error = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(2, 0, 10, 0) };

    public DialogForm()
    {
        error.SetResourceReference(TextBlock.ForegroundProperty, "Bad");
        Children.Add(error);
    }

    public string Error
    {
        set => error.Text = value;
    }

    public DialogForm Add(string label, FrameworkElement field) => Add(Labeled(label, field));

    /// <summary>Adds an element above the error message.</summary>
    public DialogForm Add(UIElement element)
    {
        Children.Insert(Children.Count - 1, element);
        return this;
    }

    /// <summary>Adds two fields next to each other, the first one with a fixed width.</summary>
    public DialogForm AddPair(string firstLabel, FrameworkElement first, double firstWidth, string secondLabel, FrameworkElement second)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new() { Width = new GridLength(firstWidth) });
        row.ColumnDefinitions.Add(new());
        var secondField = Labeled(secondLabel, second);
        Grid.SetColumn(secondField, 1);
        row.Children.Add(Labeled(firstLabel, first));
        row.Children.Add(secondField);
        return Add(row);
    }

    private static HeaderedContentControl Labeled(string label, FrameworkElement field)
    {
        if (field is ComboBox)
            field.HorizontalAlignment = HorizontalAlignment.Stretch;
        return new HeaderedContentControl { Header = label, Content = field };
    }
}
