using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace EInvoice.Desktop.Controls;

internal static class PopupFrame
{
    /// <summary>A popup below the target with the rounded frame all popups of the app share.</summary>
    public static Popup Create(UIElement target, UIElement content, double cornerRadius = 12)
    {
        var frame = new Border
        {
            Child = content,
            CornerRadius = new CornerRadius(cornerRadius),
            Padding = new Thickness(6),
            BorderThickness = new Thickness(1),
        };
        frame.SetResourceReference(Border.BackgroundProperty, "Solid");
        frame.SetResourceReference(Border.BorderBrushProperty, "Hair");
        return new Popup { Child = frame, PlacementTarget = target, StaysOpen = false, AllowsTransparency = true, VerticalOffset = 4 };
    }

    /// <summary>Moves the selection by one entry without leaving the list.</summary>
    public static void MoveSelection(ListBox list, int step)
    {
        list.SelectedIndex = Math.Clamp(list.SelectedIndex + step, 0, list.Items.Count - 1);
        list.ScrollIntoView(list.SelectedItem);
    }
}
