using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Controls;

/// <summary>Selection field for customers with search, "New customer" and the saved customers.</summary>
public class CustomerPicker : Grid
{
    private const string ArrowIcon = "\uE70D";

    private readonly IReadOnlyList<Customer> customers;
    private readonly TextBlock label = new() { FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button field = new() { Height = 40, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(16, 0, 14, 0) };
    private readonly TextBox search = new() { Margin = new Thickness(4, 4, 4, 6) };
    private readonly ListBox list = new() { MaxHeight = 300, FontSize = 14, DisplayMemberPath = nameof(Customer.Display) };
    private readonly TextBlock noResult = new() { Text = Strings.NoCustomerFound, Margin = new Thickness(14, 8, 14, 12) };
    private readonly Popup popup;

    public CustomerPicker(IReadOnlyList<Customer> customers)
    {
        this.customers = customers;
        BuildField();
        var panel = BuildPanel();
        popup = PopupFrame.Create(field, panel, cornerRadius: 16);
        Children.Add(field);
        Children.Add(popup);

        field.Click += (_, _) => Open();
        search.TextChanged += (_, _) => Filter();
        search.PreviewKeyDown += OnSearchKeyDown;
        panel.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape)
                return;
            popup.IsOpen = false;
            field.Focus();
            e.Handled = true;
        };
        list.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && list.SelectedItem is Customer customer)
                Choose(customer);
        };
        list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if ((e.OriginalSource as FrameworkElement)?.DataContext is Customer customer)
                Choose(customer);
        };
        Show("");
    }

    /// <summary>Raised with the chosen customer, or with null for a new one.</summary>
    public event Action<Customer?>? Picked;

    /// <summary>Shows the name of the current customer in the closed field.</summary>
    public void Show(string name)
    {
        label.Text = name.Trim() == "" ? Strings.ChooseCustomer : name;
        AutomationProperties.SetName(field, Strings.CustomerFieldName.With(label.Text));
    }

    private void BuildField()
    {
        var arrow = new TextBlock { Text = ArrowIcon, FontSize = 11 };
        arrow.SetResourceReference(StyleProperty, "Icon");
        DockPanel.SetDock(arrow, Dock.Right);
        var face = new DockPanel();
        face.Children.Add(arrow);
        face.Children.Add(label);
        field.Content = face;
        field.SetResourceReference(StyleProperty, "Quiet");
    }

    private StackPanel BuildPanel()
    {
        var placeholder = new TextBlock
        {
            Text = Strings.SearchCustomers,
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(17, 0, 0, 2),
        };
        placeholder.SetResourceReference(StyleProperty, "Soft");
        search.TextChanged += (_, _) => placeholder.Show(search.Text == "");
        AutomationProperties.SetName(search, Strings.SearchCustomers);
        var searchRow = new Grid();
        searchRow.Children.Add(search);
        searchRow.Children.Add(placeholder);

        var add = new Button { Content = Strings.NewCustomer, Height = 38, Margin = new Thickness(4, 0, 4, 6), HorizontalAlignment = HorizontalAlignment.Stretch };
        add.SetResourceReference(StyleProperty, "Primary");
        add.Click += (_, _) => Choose(null);

        list.SetResourceReference(StyleProperty, "Rows");
        AutomationProperties.SetName(list, Strings.Customers);
        noResult.SetResourceReference(StyleProperty, "Soft");

        var panel = new StackPanel();
        panel.Children.Add(searchRow);
        panel.Children.Add(add);
        panel.Children.Add(list);
        panel.Children.Add(noResult);
        return panel;
    }

    private void Open()
    {
        search.Text = "";
        Filter();
        ((FrameworkElement)popup.Child).Width = Math.Max(field.ActualWidth, 280);
        popup.IsOpen = true;
        Dispatcher.BeginInvoke(() => search.Focus(), DispatcherPriority.Input);
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (list.Items.Count == 0 || e.Key is not (Key.Down or Key.Up or Key.Enter))
            return;
        if (e.Key == Key.Enter)
            Choose((Customer)(list.SelectedItem ?? list.Items[0]));
        else
            PopupFrame.MoveSelection(list, e.Key == Key.Down ? 1 : -1);
        e.Handled = true;
    }

    private void Filter()
    {
        var query = search.Text.Trim();
        list.ItemsSource = customers.Where(c => c.Matches(query)).ToList();
        noResult.Show(list.Items.Count == 0 && customers.Count > 0);
    }

    private void Choose(Customer? customer)
    {
        popup.IsOpen = false;
        Picked?.Invoke(customer);
    }
}
