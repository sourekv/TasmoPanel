using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace TasmoPanel.Services;

/// <summary>
/// Follows the Windows "app mode" (Settings → Personalization → Colors → light/dark) and swaps
/// the brush resources in App.Resources. XAML uses DynamicResource, so everything repaints live.
/// </summary>
public static class ThemeManager
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private static readonly Dictionary<string, string> Dark = new()
    {
        ["BgBrush"] = "#18191C",
        ["PanelBrush"] = "#202226",
        ["CardBrush"] = "#2A2C31",
        ["CardHoverBrush"] = "#32353B",
        ["BorderBrush"] = "#3A3D44",
        ["TextBrush"] = "#ECEDEF",
        ["MutedBrush"] = "#9A9DA5",
        ["AccentBrush"] = "#F2A93B",
        ["AccentTextBrush"] = "#1B1408",
        ["DangerBrush"] = "#E5534B",
        ["PowerOffBrush"] = "#3A3D44",
        ["CardOnBorderBrush"] = "#66F2A93B",
        ["SwatchStrokeBrush"] = "#55FFFFFF",
    };

    private static readonly Dictionary<string, string> Light = new()
    {
        ["BgBrush"] = "#F4F5F7",
        ["PanelBrush"] = "#E8EAEE",
        ["CardBrush"] = "#FFFFFF",
        ["CardHoverBrush"] = "#DADDE4",
        ["BorderBrush"] = "#CDD1D8",
        ["TextBrush"] = "#1B1C1F",
        ["MutedBrush"] = "#62666F",
        ["AccentBrush"] = "#F2A93B",
        ["AccentTextBrush"] = "#1B1408",
        ["DangerBrush"] = "#C6372D",
        ["PowerOffBrush"] = "#E1E4E9",
        ["CardOnBorderBrush"] = "#B3E8962A",
        ["SwatchStrokeBrush"] = "#40000000",
    };

    public static bool IsDark { get; private set; } = true;

    public static void Start()
    {
        Apply(ReadSystemIsDark());
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color)) return;
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                var dark = ReadSystemIsDark();
                if (dark != IsDark) Apply(dark);
            });
        };
        // Windows created later get their title bar coloured as soon as they have a handle.
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((s, _) => ApplyTitleBar((Window)s)));
    }

    public static bool ReadSystemIsDark()
    {
        // Override for testing without touching Windows settings: TASMOPANEL_THEME=light|dark
        var forced = Environment.GetEnvironmentVariable("TASMOPANEL_THEME");
        if (string.Equals(forced, "light", StringComparison.OrdinalIgnoreCase)) return false;
        if (string.Equals(forced, "dark", StringComparison.OrdinalIgnoreCase)) return true;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
        }
        catch
        {
            return true;
        }
    }

    public static void Apply(bool dark)
    {
        IsDark = dark;
        var res = Application.Current.Resources;
        foreach (var (key, hex) in dark ? Dark : Light)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            res[key] = brush;
        }
        foreach (Window w in Application.Current.Windows) ApplyTitleBar(w);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private static void ApplyTitleBar(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        int on = IsDark ? 1 : 0;
        // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Windows 10 20H1+ / Windows 11)
        DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));
    }
}
