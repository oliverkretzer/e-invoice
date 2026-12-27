using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using EInvoice.Desktop.Controls;

namespace EInvoice.Desktop;

/// <summary>Gives input fields their visible label as the name announced by screen readers.</summary>
public static class Accessibility
{
    public static void NameField(HeaderedContentControl field)
    {
        if (field is not { Header: string label, Content: UIElement content } || AutomationProperties.GetName(content) != "")
            return;
        AutomationProperties.SetName(content is DateBox dateBox ? dateBox.Children[0] : content, label);
    }

    /// <summary>Names all fields below the given element, including those that have not been loaded yet.</summary>
    public static void NameFields(DependencyObject root)
    {
        if (root is HeaderedContentControl field)
            NameField(field);
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            NameFields(child);
    }
}
