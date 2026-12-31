using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using UniZip.App.Helpers;
using UniZip.Core.Models;
using Windows.UI;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace UniZip.App.Services;

/// <summary>
/// Centralizes native WinUI 3 System/Dark/Light theme propagation, bundled Khmer font resolution,
/// and titlebar / DWM caption syncing across every window and modal.
/// </summary>
public static class ThemeService
{
    public const string BundledUiFontPath = "ms-appx:///Assets/Fonts/AgentosUI.ttf#AgentosUI";
    public const string BundledMonoFontPath = "ms-appx:///Assets/Fonts/UniShellMono-Khmer.ttf#UniShellMono-Khmer";

    public static ElementTheme ToElementTheme(AppThemeMode mode) => mode switch
    {
        AppThemeMode.Dark => ElementTheme.Dark,
        AppThemeMode.Light => ElementTheme.Light,
        _ => ElementTheme.Default
    };

    public static bool IsEffectiveDark(AppThemeMode mode, UISettings? uiSettings = null)
    {
        if (mode == AppThemeMode.Dark) return true;
        if (mode == AppThemeMode.Light) return false;
        uiSettings ??= new UISettings();
        Color bg = uiSettings.GetColorValue(UIColorType.Background);
        return (bg.R + bg.G + bg.B) < 384;
    }

    public static Color ParseHexColor(string hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        string s = hex.Trim().TrimStart('#');
        try
        {
            if (s.Length == 6)
            {
                return Color.FromArgb(
                    255,
                    Convert.ToByte(s[0..2], 16),
                    Convert.ToByte(s[2..4], 16),
                    Convert.ToByte(s[4..6], 16));
            }
            if (s.Length == 8)
            {
                return Color.FromArgb(
                    Convert.ToByte(s[0..2], 16),
                    Convert.ToByte(s[2..4], 16),
                    Convert.ToByte(s[4..6], 16),
                    Convert.ToByte(s[6..8], 16));
            }
        }
        catch { }
        return fallback;
    }

    public static Color AdjustBrightness(Color c, double factor)
    {
        static byte ClampByte(double v) => (byte)Math.Clamp((int)Math.Round(v), 0, 255);
        return Color.FromArgb(c.A, ClampByte(c.R * factor), ClampByte(c.G * factor), ClampByte(c.B * factor));
    }

    public static Color BlendColor(Color a, Color b, double amountB)
    {
        double amountA = 1.0 - amountB;
        return Color.FromArgb(
            255,
            (byte)Math.Clamp((int)Math.Round(a.R * amountA + b.R * amountB), 0, 255),
            (byte)Math.Clamp((int)Math.Round(a.G * amountA + b.G * amountB), 0, 255),
            (byte)Math.Clamp((int)Math.Round(a.B * amountA + b.B * amountB), 0, 255));
    }

    public static FontFamily BuildUiFontFamily(UniZipSettings settings)
    {
        string primary = string.IsNullOrWhiteSpace(settings.PrimaryFont) ? UniZipSettings.DefaultPrimaryFont : settings.PrimaryFont.Trim();
        string fallback = string.IsNullOrWhiteSpace(settings.KhmerFallbackFont) ? UniZipSettings.DefaultKhmerFont : settings.KhmerFallbackFont.Trim();

        var parts = new List<string>();
        void AddFont(string name)
        {
            if (name.Equals("AgentosUI", StringComparison.OrdinalIgnoreCase))
            {
                if (!parts.Contains(BundledUiFontPath)) parts.Add(BundledUiFontPath);
            }
            if (name.Equals("UniShellMono-Khmer", StringComparison.OrdinalIgnoreCase))
            {
                if (!parts.Contains(BundledMonoFontPath)) parts.Add(BundledMonoFontPath);
            }
            if (!parts.Contains(name)) parts.Add(name);
        }

        AddFont(primary);
        AddFont(fallback);
        if (!parts.Contains(BundledUiFontPath)) parts.Add(BundledUiFontPath);
        if (!parts.Contains("Leelawadee UI")) parts.Add("Leelawadee UI");
        if (!parts.Contains("Segoe UI")) parts.Add("Segoe UI");

        return new FontFamily(string.Join(", ", parts));
    }

    public static double ComputeLineHeight(UniZipSettings settings)
    {
        settings.NormalizeTypography();
        return settings.GetComputedLineHeight();
    }

    public static FontFamily BuildMonoFontFamily() =>
        new($"{BundledMonoFontPath}, Consolas, {BundledUiFontPath}, Leelawadee UI");

    public static void ApplyToWindow(Window window, FrameworkElement root, UniZipSettings settings, UISettings? uiSettings = null)
    {
        settings.NormalizeTypography();
        App.ApplyTypographyResources(settings);

        ElementTheme theme = ToElementTheme(settings.ThemeMode);
        bool isDark = IsEffectiveDark(settings.ThemeMode, uiSettings);

        root.RequestedTheme = theme;
        var uiFont = BuildUiFontFamily(settings);
        double fontSize = Math.Clamp(settings.FontSize, 8, 24);
        root.Resources["ContentControlThemeFontFamily"] = uiFont;
        root.Resources["AppDefaultFontFamily"] = uiFont;
        root.Resources["AppMonoFontFamily"] = BuildMonoFontFamily();
        root.Resources["ControlContentThemeFontSize"] = fontSize;

        nint hwnd = WindowNative.GetWindowHandle(window);
        ModalWindowHelper.ApplyImmersiveDarkMode(hwnd, isDark);
        SyncTitleBarButtons(window.AppWindow, isDark);
    }

    public static void SyncTitleBarButtons(AppWindow appWindow, bool isDark)
    {
        var titleBar = appWindow.TitleBar;
        if (titleBar == null) return;

        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonForegroundColor = isDark ? Colors.White : Color.FromArgb(255, 24, 24, 24);
        titleBar.ButtonInactiveForegroundColor = isDark
            ? Color.FromArgb(160, 255, 255, 255)
            : Color.FromArgb(150, 24, 24, 24);
        titleBar.ButtonHoverForegroundColor = isDark ? Colors.White : Colors.Black;
        titleBar.ButtonHoverBackgroundColor = isDark
            ? Color.FromArgb(28, 255, 255, 255)
            : Color.FromArgb(20, 0, 0, 0);
        titleBar.ButtonPressedForegroundColor = isDark ? Colors.White : Colors.Black;
        titleBar.ButtonPressedBackgroundColor = isDark
            ? Color.FromArgb(46, 255, 255, 255)
            : Color.FromArgb(36, 0, 0, 0);
    }

    public static void ApplyToDialog(ContentDialog dialog, FrameworkElement ownerRoot, UniZipSettings settings)
    {
        settings.NormalizeTypography();
        ElementTheme theme = ownerRoot.RequestedTheme;
        var uiFont = BuildUiFontFamily(settings);
        double fontSize = Math.Clamp(settings.FontSize, 8, 24);

        dialog.RequestedTheme = theme;
        dialog.XamlRoot = ownerRoot.XamlRoot;
        dialog.FontFamily = uiFont;
        dialog.FontSize = fontSize;

        if (dialog.Content is FrameworkElement contentEl)
        {
            contentEl.RequestedTheme = theme;
        }
    }

    public static void ApplyToFlyout(MenuFlyout flyout, ElementTheme theme)
    {
        var style = new Style(typeof(MenuFlyoutPresenter));
        style.Setters.Add(new Setter(FrameworkElement.RequestedThemeProperty, theme));
        style.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(10)));
        flyout.MenuFlyoutPresenterStyle = style;
    }
}
