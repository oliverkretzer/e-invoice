using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using EInvoice.Core;
using Microsoft.Win32;

namespace EInvoice.Desktop.Theming;

/// <summary>Light and dark appearance in the accent color of the user's company.</summary>
public static partial class Theme
{
    private const string PersonalizeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Brushes used by the views: key, light color, dark color.</summary>
    private static readonly (string Key, string Light, string Dark)[] Palette =
    [
        ("Ink", "#14181F", "#F1F3F6"),
        ("SoftInk", "#55606E", "#A9B2BE"),
        ("Panel", "#B3FFFFFF", "#9920252C"),
        ("Solid", "#F7F9FB", "#2A2F37"),
        ("Control", "#1214283F", "#24FFFFFF"),
        ("Field", "#B3FFFFFF", "#1CFFFFFF"),
        ("Raised", "#FFFFFF", "#3DFFFFFF"),
        ("Hover", "#0F14181F", "#14FFFFFF"),
        ("Selected", "#1A14181F", "#24FFFFFF"),
        ("Hair", "#1A14181F", "#1FFFFFFF"),
        ("Desk", "#DDE3EA", "#15181D"),
        ("Veil", "#4014181F", "#8C000000"),
        ("Good", "#1B7A48", "#6FD39B"),
        ("Bad", "#B3261E", "#FF8F85"),
        ("Warn", "#8A5A00", "#F0C063"),
    ];

    /// <summary>Resources of the WPF Fluent theme that are redirected to the brushes above.</summary>
    private static readonly Dictionary<string, string[]> FluentOverrides = new()
    {
        ["Accent"] =
        [
            "AccentFillColorDefaultBrush", "AccentFillColorSecondaryBrush", "AccentFillColorTertiaryBrush", "AccentTextFillColorPrimaryBrush",
            "TextControlFocusedBorderBrush", "ComboBoxBorderBrushFocused", "ComboBoxItemPillFillBrush",
            "CheckBoxCheckBackgroundFillChecked", "CheckBoxCheckBackgroundFillCheckedPointerOver", "CheckBoxCheckBackgroundFillCheckedPressed",
            "CheckBoxCheckBackgroundStrokeChecked", "CheckBoxCheckBackgroundStrokeCheckedPointerOver", "CheckBoxCheckBackgroundStrokeCheckedPressed",
        ],
        ["OnAccent"] =
        [
            "CheckBoxCheckGlyphForeground", "CheckBoxCheckGlyphForegroundChecked",
            "CheckBoxCheckGlyphForegroundCheckedPointerOver", "CheckBoxCheckGlyphForegroundCheckedPressed",
        ],
        ["Hair"] = ["TextControlElevationBorderBrush", "ControlElevationBorderBrush", "ControlStrokeColorDefaultBrush"],
        ["Field"] = ["TextControlBackground", "TextControlBackgroundFocused", "ComboBoxBackground", "ComboBoxBackgroundFocused"],
    };

    private static bool isListening;
    private static bool isDark;

    public static void Apply()
    {
        FollowWindows();
        isDark = App.Settings.Theme switch
        {
            ThemeChoice.Light => false,
            ThemeChoice.Dark => true,
            _ => Registry.GetValue(PersonalizeKey, "AppsUseLightTheme", 1) is 0,
        };

        var app = Application.Current;
        app.ThemeMode = isDark ? ThemeMode.Dark : ThemeMode.Light;
        var resources = app.Resources;
        foreach (var (key, light, dark) in Palette)
            resources[key] = Frozen(new SolidColorBrush(ParseColor(isDark ? dark : light)));
        resources["Edge"] = Frozen(new LinearGradientBrush(
            ParseColor(isDark ? "#4DFFFFFF" : "#FFFFFFFF"), ParseColor(isDark ? "#12FFFFFF" : "#40FFFFFF"), 90));

        var accent = ReadableAccent();
        resources["Accent"] = Frozen(new SolidColorBrush(accent));
        resources["OnAccent"] = Frozen(new SolidColorBrush(TextColorOn(accent)));
        resources["Backdrop"] = CreateBackdrop(accent);

        foreach (var (source, targets) in FluentOverrides)
        {
            foreach (var target in targets)
                resources[target] = resources[source];
        }
        resources["ControlCornerRadius"] = new CornerRadius(9);
        resources["TextControlThemeMinHeight"] = 36.0;

        foreach (Window window in app.Windows)
            ApplyTitleBar(window);
    }

    /// <summary>Colors the title bar like the background. Versions before Windows 11 ignore the calls.</summary>
    public static void ApplyTitleBar(Window window)
    {
        const int useImmersiveDarkMode = 20;
        const int captionColor = 35;
        const int systemBackdropType = 38;
        const int noBackdrop = 1;

        window.SetResourceReference(Control.BackgroundProperty, "Desk");
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;
        var desk = ((SolidColorBrush)Application.Current.Resources["Desk"]).Color;
        SetWindowAttribute(handle, useImmersiveDarkMode, isDark ? 1 : 0);
        SetWindowAttribute(handle, systemBackdropType, noBackdrop);
        SetWindowAttribute(handle, captionColor, desk.R | desk.G << 8 | desk.B << 16);
    }

    /// <exception cref="FormatException">The text is not a color.</exception>
    public static Color ParseColor(string text) => IsColor(text)
        ? (Color)ColorConverter.ConvertFromString(text)
        : throw new FormatException($"Not a color: {text}");

    /// <summary>
    /// Accepts #RRGGBB and #AARRGGBB only. The converter of WPF also understands "ContextColor" with an address
    /// that it would load, and the text may come from a backup file.
    /// </summary>
    public static bool IsColor(string text) => HexColor().IsMatch(text);

    [GeneratedRegex(@"\A#(?:[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})\z")]
    private static partial Regex HexColor();

    private static void FollowWindows()
    {
        if (isListening)
            return;
        isListening = true;
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General)
                Application.Current?.Dispatcher.BeginInvoke(Apply);
        };
    }

    /// <summary>The company color, lightened or darkened until it is legible on the current background.</summary>
    private static Color ReadableAccent()
    {
        const int maxSteps = 20;
        var configured = App.Store.LoadCompany()?.AccentColor ?? Company.DefaultAccentColor;
        var accent = ParseColor(IsColor(configured) ? configured : Company.DefaultAccentColor);
        for (int i = 0; i < maxSteps && (isDark ? Luminance(accent) < 0.25 : Luminance(accent) > 0.35); i++)
            accent = Mix(accent, isDark ? Colors.White : Colors.Black, 0.08);
        return accent;
    }

    private static Color TextColorOn(Color accent)
    {
        double limit = isDark ? 0.25 : 0.35;
        return Luminance(accent) > limit ? ParseColor("#10141A") : Colors.White;
    }

    /// <summary>
    /// What lies behind the glass panels: soft glows in the company color.
    /// Drawn by the app itself so that it also works with Windows transparency effects turned off.
    /// </summary>
    private static Brush CreateBackdrop(Color accent)
    {
        var canvas = new Rect(0, 0, 100, 100);
        var drawing = new DrawingGroup { ClipGeometry = new RectangleGeometry(canvas) };
        var desk = new SolidColorBrush(ParseColor(isDark ? "#15181D" : "#DDE3EA"));
        drawing.Children.Add(new GeometryDrawing(desk, null, new RectangleGeometry(canvas)));

        var highlight = isDark ? Mix(accent, ParseColor("#8A94A3"), 0.6) : Colors.White;
        drawing.Children.Add(Glow(new Point(4, 8), 48, 62, accent, isDark ? 120 : 130));
        drawing.Children.Add(Glow(new Point(100, 100), 60, 66, accent, isDark ? 80 : 95));
        drawing.Children.Add(Glow(new Point(70, -6), 40, 40, highlight, isDark ? 70 : 220));
        return Frozen(new DrawingBrush(drawing) { Stretch = Stretch.Fill, Viewbox = canvas, ViewboxUnits = BrushMappingMode.Absolute });
    }

    private static GeometryDrawing Glow(Point center, double radiusX, double radiusY, Color color, int opacity)
    {
        var brush = new RadialGradientBrush();
        foreach (var (offset, strength) in new[] { (0.0, 1.0), (0.35, 0.72), (0.7, 0.2), (1.0, 0.0) })
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(opacity * strength), color.R, color.G, color.B), offset));
        return new GeometryDrawing(brush, null, new EllipseGeometry(center, radiusX, radiusY));
    }

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static Color Mix(Color a, Color b, double share)
    {
        byte Channel(byte from, byte to) => (byte)(from + (to - from) * share);
        return Color.FromRgb(Channel(a.R, b.R), Channel(a.G, b.G), Channel(a.B, b.B));
    }

    /// <summary>Relative luminance as defined by WCAG 2.</summary>
    private static double Luminance(Color color)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }

    private static void SetWindowAttribute(IntPtr window, int attribute, int value) =>
        _ = DwmSetWindowAttribute(window, attribute, ref value, sizeof(int));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
