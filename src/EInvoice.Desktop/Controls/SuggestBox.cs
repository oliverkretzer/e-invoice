using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace EInvoice.Desktop.Controls;

/// <summary>Text field with suggestions. Never accepts an entry on its own, only by click or Enter.</summary>
public class SuggestBox : Grid
{
    private const int MaxSuggestions = 30;

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(SuggestBox),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private readonly TextBox input = new();
    private readonly ListBox list = new() { MaxHeight = 280, MinWidth = 260 };
    private readonly Popup popup;

    public SuggestBox()
    {
        input.SetBinding(TextBox.TextProperty, new Binding(nameof(Text)) { Source = this, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        list.SetResourceReference(StyleProperty, "Rows");
        popup = PopupFrame.Create(this, list);
        Children.Add(input);
        Children.Add(popup);

        input.TextChanged += (_, _) =>
        {
            if (input.IsKeyboardFocused)
                ShowSuggestions();
        };
        input.PreviewMouseLeftButtonUp += (_, _) =>
        {
            if (input.Text == "")
                ShowSuggestions(showAll: true);
        };
        input.PreviewKeyDown += OnInputKeyDown;
        input.LostKeyboardFocus += (_, _) =>
        {
            if (!list.IsKeyboardFocusWithin && !list.IsMouseOver)
                popup.IsOpen = false;
        };
        list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if ((e.OriginalSource as FrameworkElement)?.DataContext is { } item && list.Items.Contains(item))
                Pick(item);
        };
    }

    public event Action<SuggestBox, object>? Picked;

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>All possible entries. They are filtered by the text they are shown with.</summary>
    public IReadOnlyList<object>? Source { get; set; }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == AutomationProperties.NameProperty)
            AutomationProperties.SetName(input, (string)e.NewValue);
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down when !popup.IsOpen:
                ShowSuggestions(showAll: true);
                break;
            case Key.Down or Key.Up when popup.IsOpen:
                PopupFrame.MoveSelection(list, e.Key == Key.Down ? 1 : -1);
                break;
            case Key.Enter when popup.IsOpen && list.SelectedItem != null:
                Pick(list.SelectedItem);
                break;
            case Key.Escape:
                popup.IsOpen = false;
                return;
            default:
                return;
        }
        e.Handled = true;
    }

    /// <param name="showAll">Also shows suggestions if nothing has been typed yet.</param>
    private void ShowSuggestions(bool showAll = false)
    {
        var query = input.Text.Trim();
        var hits = query == "" && !showAll
            ? []
            : (Source ?? []).Where(item => item.ToString()!.Contains(query, StringComparison.CurrentCultureIgnoreCase)).Take(MaxSuggestions).ToList();
        list.ItemsSource = hits;
        popup.MinWidth = ActualWidth;
        popup.IsOpen = hits.Count > 0;
    }

    private void Pick(object item)
    {
        popup.IsOpen = false;
        Picked?.Invoke(this, item);
        input.CaretIndex = input.Text.Length;
    }
}
