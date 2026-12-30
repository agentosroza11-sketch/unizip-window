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
/// Centralizes WinUI 3 System/Dark/Light theme propagation, 14 built-in Agentech color palettes,
/// bundled Khmer font resolution, and titlebar / DWM caption syncing across every window and modal.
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
        string primary = string.IsNullOrWhiteSpace(settings.PrimaryFont) ? "AgentosUI" : settings.PrimaryFont.Trim();
        string fallback = string.IsNullOrWhiteSpace(settings.KhmerFallbackFont) ? "AgentosUI" : settings.KhmerFallbackFont.Trim();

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

    public static FontFamily BuildMonoFontFamily() =>
        new($"{BundledMonoFontPath}, Consolas, {BundledUiFontPath}, Leelawadee UI");

    /// <summary>
    /// Applies the selected color palette brushes onto a root element's resource dictionary
    /// (and refreshes the element's theme so {ThemeResource} brushes re-evaluate live).
    /// </summary>
    public static void ApplyPaletteToElement(FrameworkElement root, UniZipSettings settings, bool isDark)
    {
        var palette = ColorPalettes.Resolve(settings.ColorPaletteName);
        Color baseAccent = ParseHexColor(palette.AccentHex, Color.FromArgb(255, 74, 96, 122));

        // Ensure good contrast for text/buttons in both Dark and Light modes
        Color primaryFill = isDark ? BlendColor(baseAccent, Colors.White, 0.22) : baseAccent;
        Color secondaryFill = isDark ? BlendColor(primaryFill, Colors.White, 0.10) : AdjustBrightness(baseAccent, 0.90);
        Color tertiaryFill = isDark ? AdjustBrightness(primaryFill, 0.88) : AdjustBrightness(baseAccent, 0.80);
        Color accentText = isDark ? BlendColor(baseAccent, Colors.White, 0.42) : AdjustBrightness(baseAccent, 0.85);

        // Compute readable foreground on the accent button fill
        double luminance = (0.299 * primaryFill.R + 0.587 * primaryFill.G + 0.114 * primaryFill.B) / 255.0;
        Color onAccentText = luminance > 0.62 ? Color.FromArgb(255, 16, 20, 24) : Colors.White;

        var res = root.Resources;
        res["SystemAccentColor"] = primaryFill;
        res["AccentFillColorDefaultBrush"] = new SolidColorBrush(primaryFill);
        res["AccentFillColorSecondaryBrush"] = new SolidColorBrush(secondaryFill);
        res["AccentFillColorTertiaryBrush"] = new SolidColorBrush(tertiaryFill);
        res["AccentTextFillColorPrimaryBrush"] = new SolidColorBrush(accentText);
        res["AccentTextFillColorSecondaryBrush"] = new SolidColorBrush(accentText);
        res["AccentTextFillColorTertiaryBrush"] = new SolidColorBrush(primaryFill);
        res["TextOnAccentFillColorPrimaryBrush"] = new SolidColorBrush(onAccentText);
        res["TextOnAccentFillColorSecondaryBrush"] = new SolidColorBrush(onAccentText);
        res["UniZipActivePaneBorderBrush"] = new SolidColorBrush(primaryFill);
    }

    public static void ApplyToWindow(Window window, FrameworkElement root, UniZipSettings settings, UISettings? uiSettings = null)
    {
        ElementTheme theme = ToElementTheme(settings.ThemeMode);
        bool isDark = IsEffectiveDark(settings.ThemeMode, uiSettings);

        ApplyPaletteToElement(root, settings, isDark);

        // Toggle briefly if already at the same theme so ThemeResource overrides refresh immediately
        if (root.RequestedTheme == theme && root.IsLoaded)
        {
            root.RequestedTheme = isDark ? ElementTheme.Light : ElementTheme.Dark;
        }
        root.RequestedTheme = theme;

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
        bool isDark = IsEffectiveDark(settings.ThemeMode);
        ApplyPaletteToElement(dialog, settings, isDark);
        dialog.RequestedTheme = ownerRoot.RequestedTheme;
        dialog.XamlRoot = ownerRoot.XamlRoot;
        dialog.FontFamily = BuildUiFontFamily(settings);
        dialog.CornerRadius = new CornerRadius(16);
    }

    public static void ApplyToFlyout(MenuFlyout flyout, ElementTheme theme)
    {
        var style = new Style(typeof(MenuFlyoutPresenter));
        style.Setters.Add(new Setter(FrameworkElement.RequestedThemeProperty, theme));
        style.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(10)));
        flyout.MenuFlyoutPresenterStyle = style;
    }
}
