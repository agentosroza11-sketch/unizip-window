using System.Runtime.InteropServices;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using UniZip.App.Services;
using UniZip.Core.Models;

namespace UniZip.App.Helpers;

/// <summary>
/// Win32 DWM helpers for true Windows 11 rounded corners, immersive dark mode, smooth borderless
/// header dragging, and factories for Unifus-styled rounded ContentDialogs with right-pinned X buttons.
/// </summary>
public static class ModalWindowHelper
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    private const uint WM_NCLBUTTONDOWN = 0x00A1;
    private const nint HTCAPTION = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    public static void ApplyRoundedWindowCorners(nint hwnd)
    {
        if (hwnd == 0) return;
        int pref = DWMWCP_ROUND;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
    }

    public static void ApplyImmersiveDarkMode(nint hwnd, bool isDark)
    {
        if (hwnd == 0) return;
        int dark = isDark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    public static void BeginWindowDrag(nint hwnd)
    {
        if (hwnd == 0) return;
        ReleaseCapture();
        SendMessage(hwnd, WM_NCLBUTTONDOWN, HTCAPTION, 0);
    }

    public static void AttachDragRegion(FrameworkElement dragRegion, nint hwnd)
    {
        dragRegion.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(dragRegion).Properties.IsLeftButtonPressed)
            {
                BeginWindowDrag(hwnd);
            }
        };
    }

    /// <summary>
    /// Creates a standardized rounded ContentDialog (CornerRadius=12) with the universal 2-column
    /// Unifus header (icon + title on the left, transparent X close button on the right).
    /// </summary>
    public static ContentDialog CreateRoundedDialog(
        FrameworkElement ownerRoot,
        UniZipSettings settings,
        string title,
        object content,
        string? primaryButtonText = null,
        string? closeButtonText = null,
        ContentDialogButton defaultButton = ContentDialogButton.Primary,
        string? iconGlyph = null)
    {
        var dialog = new ContentDialog
        {
            Content = content,
            DefaultButton = defaultButton,
            CornerRadius = new CornerRadius(12)
        };

        if (!string.IsNullOrEmpty(primaryButtonText))
            dialog.PrimaryButtonText = primaryButtonText;
        if (!string.IsNullOrEmpty(closeButtonText))
            dialog.CloseButtonText = closeButtonText;

        dialog.Resources["OverlayCornerRadius"] = new CornerRadius(12);
        dialog.Title = CreateDialogTitleBar(title, settings.Language, () => dialog.Hide(), iconGlyph);
        ThemeService.ApplyToDialog(dialog, ownerRoot, settings);
        return dialog;
    }

    /// <summary>
    /// Creates a Unifus destructive confirmation dialog (CornerRadius=12, DefaultButton=Close,
    /// critical-tinted warning glyph, inline Warning InfoBar, and target summary card).
    /// </summary>
    public static ContentDialog CreateDestructiveConfirmDialog(
        FrameworkElement ownerRoot,
        UniZipSettings settings,
        string title,
        string warningMessage,
        string targetSummaryTitle,
        string targetSummaryDetails,
        string destructiveButtonText,
        string cancelButtonText)
    {
        var body = new StackPanel { Spacing = 12, MinWidth = 380 };

        body.Children.Add(new InfoBar
        {
            IsOpen = true,
            IsClosable = false,
            Severity = InfoBarSeverity.Warning,
            Title = LocalizationService.Get("DeleteWarningTitle", settings.Language),
            Message = warningMessage
        });

        var surfaceStyle = Application.Current.Resources["AppSurfaceStyle"] as Style;
        var captionStyle = Application.Current.Resources["AppCaptionStyle"] as Style;

        var summaryContent = new StackPanel { Spacing = 4 };
        summaryContent.Children.Add(new TextBlock
        {
            Text = targetSummaryTitle,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });
        summaryContent.Children.Add(new TextBlock
        {
            Text = targetSummaryDetails,
            Style = captionStyle,
            TextWrapping = TextWrapping.Wrap
        });

        body.Children.Add(new Border
        {
            Style = surfaceStyle,
            Padding = new Thickness(12),
            Child = summaryContent
        });

        var dialog = new ContentDialog
        {
            Content = body,
            PrimaryButtonText = destructiveButtonText,
            CloseButtonText = cancelButtonText,
            DefaultButton = ContentDialogButton.Close,
            CornerRadius = new CornerRadius(12)
        };

        dialog.Resources["OverlayCornerRadius"] = new CornerRadius(12);
        Brush? criticalBrush = Application.Current.Resources.TryGetValue("SystemFillColorCriticalBrush", out object? b)
            ? b as Brush
            : null;
        dialog.Title = CreateDialogTitleBar(title, settings.Language, () => dialog.Hide(), "\uE7BA", criticalBrush);
        ThemeService.ApplyToDialog(dialog, ownerRoot, settings);
        return dialog;
    }

    public static Grid CreateDialogTitleBar(
        string title,
        AppLanguage lang,
        Action onClose,
        string? iconGlyph = null,
        Brush? iconForeground = null)
    {
        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var leftPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (!string.IsNullOrEmpty(iconGlyph))
        {
            var icon = new FontIcon
            {
                Glyph = iconGlyph,
                FontSize = 15,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (iconForeground != null)
                icon.Foreground = iconForeground;
            AutomationProperties.SetAccessibilityView(icon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            leftPanel.Children.Add(icon);
        }

        var sectionTitleStyle = Application.Current.Resources["AppSectionTitleStyle"] as Style;
        leftPanel.Children.Add(new TextBlock
        {
            Text = title,
            Style = sectionTitleStyle,
            FontSize = 15,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var closeBtn = new Button
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 6, 8, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Content = new FontIcon { Glyph = "\uE8BB", FontSize = 12 }
        };
        AutomationProperties.SetAutomationId(closeBtn, "ModalCloseButton");
        AutomationProperties.SetName(closeBtn, LocalizationService.Get("CloseModal", lang));
        closeBtn.Click += (_, _) => onClose();

        Grid.SetColumn(leftPanel, 0);
        Grid.SetColumn(closeBtn, 1);
        grid.Children.Add(leftPanel);
        grid.Children.Add(closeBtn);
        return grid;
    }
}
