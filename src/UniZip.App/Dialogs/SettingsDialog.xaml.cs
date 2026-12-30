using System.Reflection;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;

namespace UniZip.App.Dialogs;

public sealed partial class SettingsDialog : ContentDialog
{
    private readonly UniZipSettings _settings;
    private bool _initializing = true;
    private string? _detected7zPath;

    public bool Applied { get; private set; }

    public SettingsDialog(UniZipSettings settings)
    {
        InitializeComponent();
        _settings = settings;

        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        string verText = ver != null
            ? $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}"
            : "1.4.0";
        AboutVersionText.Text = $"UniZip v{verText}";

        MachineIdPreviewBox.FontFamily = ThemeService.BuildMonoFontFamily();
        PalettePreviewHexText.FontFamily = ThemeService.BuildMonoFontFamily();

        LoadValues();
        _initializing = false;
        ApplyLocalization();
        UpdatePalettePreview();
        UpdateFontPreviewAndVerification();
        UpdateMachineIdPreview();
    }

    private void LoadValues()
    {
        LanguageCombo.SelectedIndex = _settings.Language == AppLanguage.Khmer ? 0 : 1;
        AppThemeCombo.SelectedIndex = (int)_settings.ThemeMode;

        PaletteCombo.Items.Clear();
        int selectedPaletteIdx = 0;
        for (int i = 0; i < ColorPalettes.All.Count; i++)
        {
            var pal = ColorPalettes.All[i];
            PaletteCombo.Items.Add(new ComboBoxItem { Content = pal.Name, Tag = pal.Name });
            if (pal.Name.Equals(_settings.ColorPaletteName, StringComparison.OrdinalIgnoreCase))
                selectedPaletteIdx = i;
        }
        PaletteCombo.SelectedIndex = selectedPaletteIdx;

        ShowHintsBarSwitch.IsOn = _settings.ShowShortcutHintsBar;
        PrimaryFontBox.Text = string.IsNullOrWhiteSpace(_settings.PrimaryFont) ? "AgentosUI" : _settings.PrimaryFont;
        KhmerFontBox.Text = string.IsNullOrWhiteSpace(_settings.KhmerFallbackFont) ? "AgentosUI" : _settings.KhmerFallbackFont;
        FontSizeBox.Value = _settings.FontSize < 9 ? 12 : _settings.FontSize;
        KhmerLineHeightBox.Value = _settings.KhmerLineHeight < 1.15 ? 1.45 : _settings.KhmerLineHeight;

        DefaultFormatCombo.SelectedIndex = (int)_settings.DefaultArchiveFormat;
        DefaultLevelCombo.SelectedIndex = _settings.DefaultCompressionLevel switch
        {
            CompressionLevelOption.Store => 0,
            CompressionLevelOption.Fast => 1,
            CompressionLevelOption.Normal => 2,
            CompressionLevelOption.Maximum => 3,
            _ => 4
        };
        Custom7zPathBox.Text = _settings.Custom7zPath;

        var archiveSvc = new ArchiveService(_settings.Custom7zPath);
        _detected7zPath = archiveSvc.FindSevenZipExecutable();
        SevenZipStatusBar.Severity = _detected7zPath != null ? InfoBarSeverity.Success : InfoBarSeverity.Warning;

        DefaultBiosCheck.IsChecked = _settings.DefaultBindingFlags.HasFlag(HardwareBindingFlags.SystemBios);
        DefaultDiskCheck.IsChecked = _settings.DefaultBindingFlags.HasFlag(HardwareBindingFlags.Disk);
        DefaultBakCheck.IsChecked = _settings.DefaultBackupAsBak;

        DefaultBiosCheck.Checked += (_, _) => UpdateMachineIdPreview();
        DefaultBiosCheck.Unchecked += (_, _) => UpdateMachineIdPreview();
        DefaultDiskCheck.Checked += (_, _) => UpdateMachineIdPreview();
        DefaultDiskCheck.Unchecked += (_, _) => UpdateMachineIdPreview();
    }

    private void ApplyLocalization()
    {
        AppLanguage lang = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;
        TitleText.Text = LocalizationService.Get("SettingsTitle", lang);
        AutomationProperties.SetName(ModalCloseButton, LocalizationService.Get("CloseModal", lang));
        PrimaryButtonText = LocalizationService.Get("Apply", lang);
        CloseButtonText = LocalizationService.Get("Cancel", lang);
        NavAppearanceText.Text = LocalizationService.Get("NavAppearance", lang);
        NavFontsText.Text = LocalizationService.Get("NavFonts", lang);
        NavArchiveText.Text = LocalizationService.Get("NavArchive", lang);
        NavSecurityText.Text = LocalizationService.Get("NavSecurity", lang);
        NavAboutText.Text = LocalizationService.Get("NavAbout", lang);
        SidebarLangText.Text = LocalizationService.Get("LangButtonSidebar", lang);
        LblLanguage.Text = LocalizationService.Get("LblLanguage", lang);
        LblAppTheme.Text = LocalizationService.Get("LblAppTheme", lang);
        LblColorPalette.Text = LocalizationService.Get("LblColorPalette", lang);
        ThemeSystemItem.Content = LocalizationService.Get("ThemeSystem", lang);
        ThemeDarkItem.Content = LocalizationService.Get("ThemeDark", lang);
        ThemeLightItem.Content = LocalizationService.Get("ThemeLight", lang);
        ShowHintsBarSwitch.Header = LocalizationService.Get("LblHintsSwitch", lang);
        ShowHintsBarSwitch.OnContent = LocalizationService.Get("SwitchOn", lang);
        ShowHintsBarSwitch.OffContent = LocalizationService.Get("SwitchOff", lang);
        LblPrimaryFont.Text = LocalizationService.Get("LblPrimaryFont", lang);
        LblKhmerFont.Text = LocalizationService.Get("LblKhmerFont", lang);
        FontSizeBox.Header = LocalizationService.Get("LblFontSize", lang);
        KhmerLineHeightBox.Header = LocalizationService.Get("LblKhmerLineHeight", lang);
        LblKhmerPreview.Text = LocalizationService.Get("LblKhmerPreview", lang);
        LblDefaultFormat.Text = LocalizationService.Get("LblDefaultFormat", lang);
        LblDefaultLevel.Text = LocalizationService.Get("LblDefaultLevel", lang);
        LblCustom7z.Text = LocalizationService.Get("LblCustom7z", lang);
        SevenZipStatusBar.Title = LocalizationService.Get("SevenZipTitle", lang);
        SevenZipStatusBar.Message = _detected7zPath != null
            ? $"{LocalizationService.Get("SevenZipFoundPrefix", lang)} {_detected7zPath}"
            : LocalizationService.Get("SevenZipMissingMsg", lang);
        PaletteAccentBadgeText.Text = LocalizationService.Get("AccentBadge", lang);
        LblDefaultBinding.Text = LocalizationService.Get("LblDefaultBinding", lang);
        DefaultBiosCheck.Content = LocalizationService.Get("ChkBios", lang);
        DefaultDiskCheck.Content = LocalizationService.Get("ChkDisk", lang);
        DefaultBakCheck.Content = LocalizationService.Get("ChkBackupBak", lang);
        LblThisPcId.Text = LocalizationService.Get("LblThisPcId", lang);
        CopyMachineIdBtn.Content = LocalizationService.Get("Copy", lang);
        AboutDescText.Text = LocalizationService.Get("AboutDesc", lang);
        CopyrightLine1Text.Text = LocalizationService.Get("CopyrightLine1", lang);
        CopyrightLine2Text.Text = LocalizationService.Get("CopyrightLine2", lang);
        UpdateFontPreviewAndVerification();
    }

    private ColorPaletteDefinition GetSelectedPalette()
    {
        string? name = (PaletteCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        return ColorPalettes.Resolve(name);
    }

    private void UpdatePalettePreview()
    {
        if (PaletteSwatchesPanel == null) return;
        var pal = GetSelectedPalette();
        PalettePreviewNameText.Text = pal.Name;
        PalettePreviewHexText.Text = $"{pal.AccentHex}  •  {pal.SurfaceHex}";

        Color accent = ThemeService.ParseHexColor(pal.AccentHex, Color.FromArgb(255, 74, 96, 122));
        double lum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
        PaletteAccentBadge.Background = new SolidColorBrush(accent);
        PaletteAccentBadgeText.Foreground = new SolidColorBrush(lum > 0.62 ? Color.FromArgb(255, 16, 20, 24) : Colors.White);

        PaletteSwatchesPanel.Children.Clear();
        foreach (string hex in pal.SwatchHexes)
        {
            Color c = ThemeService.ParseHexColor(hex, accent);
            var dot = new Ellipse
            {
                Width = 22,
                Height = 22,
                Fill = new SolidColorBrush(c),
                Stroke = new SolidColorBrush(Color.FromArgb(90, 128, 128, 128)),
                StrokeThickness = 1
            };
            ToolTipService.SetToolTip(dot, hex);
            PaletteSwatchesPanel.Children.Add(dot);
        }

        // Live-preview selected palette & theme inside SettingsDialog
        AppThemeMode previewMode = (AppThemeMode)Math.Clamp(AppThemeCombo.SelectedIndex, 0, 2);
        bool isDark = ThemeService.IsEffectiveDark(previewMode);
        var temp = new UniZipSettings { ColorPaletteName = pal.Name, ThemeMode = previewMode };
        ThemeService.ApplyPaletteToElement(this, temp, isDark);

        ElementTheme targetTheme = ThemeService.ToElementTheme(previewMode);
        if (IsLoaded && RequestedTheme == targetTheme)
            RequestedTheme = isDark ? ElementTheme.Light : ElementTheme.Dark;
        RequestedTheme = targetTheme;
    }

    private void UpdateFontPreviewAndVerification()
    {
        if (KhmerSamplePreviewText == null || KhmerGlyphInfoBar == null) return;

        string primary = string.IsNullOrWhiteSpace(PrimaryFontBox.Text) ? "AgentosUI" : PrimaryFontBox.Text.Trim();
        string fallback = string.IsNullOrWhiteSpace(KhmerFontBox.Text) ? "AgentosUI" : KhmerFontBox.Text.Trim();
        double size = double.IsNaN(FontSizeBox.Value) ? 12 : Math.Clamp(FontSizeBox.Value, 9, 22);
        double lh = double.IsNaN(KhmerLineHeightBox.Value) ? 1.45 : Math.Clamp(KhmerLineHeightBox.Value, 1.15, 2.0);

        var temp = new UniZipSettings
        {
            PrimaryFont = primary,
            KhmerFallbackFont = fallback,
            FontSize = size,
            KhmerLineHeight = lh
        };

        KhmerSamplePreviewText.FontFamily = ThemeService.BuildUiFontFamily(temp);
        KhmerSamplePreviewText.FontSize = size;
        KhmerSamplePreviewText.LineHeight = Math.Round(size * lh, 1);

        var check = FontVerificationService.VerifyKhmerCoverage(primary, fallback);
        AppLanguage lang = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;
        if (check.AllCovered)
        {
            KhmerGlyphInfoBar.Severity = InfoBarSeverity.Success;
            KhmerGlyphInfoBar.Title = LocalizationService.Get("KhmerInfoTitle", lang);
            KhmerGlyphInfoBar.Message = lang == AppLanguage.Khmer
                ? $"បានផ្ទៀងផ្ទាត់ពុម្ពអក្សរ {check.FontName}៖ ក (U+1780), ្ (U+17D2), ែ (U+17C2), ០ (U+17E0) ពេញលេញ។"
                : $"Verified {check.FontName}: ក (U+1780), ្ (U+17D2), ែ (U+17C2), ០ (U+17E0) all covered.";
        }
        else
        {
            KhmerGlyphInfoBar.Severity = InfoBarSeverity.Informational;
            KhmerGlyphInfoBar.Title = LocalizationService.Get("KhmerInfoFallbackTitle", lang);
            KhmerGlyphInfoBar.Message = lang == AppLanguage.Khmer
                ? "ប្រើប្រាស់ពុម្ពអក្សរខ្មែរបង្កប់ AgentosUI ជាជំនួយសម្រាប់អក្សរខ្មែរ និងជើងអក្សរ (Coeng)។"
                : "Using bundled AgentosUI Khmer fallback for full Unicode & Coeng subscript coverage.";
        }
    }

    private void UpdateMachineIdPreview()
    {
        HardwareBindingFlags flags = HardwareBindingFlags.None;
        if (DefaultBiosCheck.IsChecked == true) flags |= HardwareBindingFlags.SystemBios;
        if (DefaultDiskCheck.IsChecked == true) flags |= HardwareBindingFlags.Disk;
        MachineIdPreviewBox.Text = HardwareIdService.GetMachineId(flags);
    }

    private void OnNavSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (AppearancePanel == null) return;
        string? tag = (NavList.SelectedItem as ListViewItem)?.Tag?.ToString();
        AppearancePanel.Visibility = tag == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        FontsPanel.Visibility = tag == "Fonts" ? Visibility.Visible : Visibility.Collapsed;
        ArchivePanel.Visibility = tag == "Archive" ? Visibility.Visible : Visibility.Collapsed;
        SecurityPanel.Visibility = tag == "Security" ? Visibility.Visible : Visibility.Collapsed;
        AboutPanel.Visibility = tag == "About" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnLanguageComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        ApplyLocalization();
    }

    private void OnSidebarLangToggleClick(object sender, RoutedEventArgs e)
    {
        LanguageCombo.SelectedIndex = LanguageCombo.SelectedIndex == 0 ? 1 : 0;
        ApplyLocalization();
    }

    private void OnAppThemeComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        RequestedTheme = AppThemeCombo.SelectedIndex switch
        {
            1 => ElementTheme.Dark,
            2 => ElementTheme.Light,
            _ => ElementTheme.Default
        };
        UpdatePalettePreview();
    }

    private void OnPaletteComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        UpdatePalettePreview();
    }

    private void OnFontSettingChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing) return;
        UpdateFontPreviewAndVerification();
    }

    private void OnFontMetricChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_initializing) return;
        UpdateFontPreviewAndVerification();
    }

    private void OnCopyMachineIdClick(object sender, RoutedEventArgs e)
    {
        var dp = new DataPackage();
        dp.SetText(MachineIdPreviewBox.Text);
        Clipboard.SetContent(dp);
    }

    private void OnModalCloseClick(object sender, RoutedEventArgs e) => Hide();

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        _settings.Language = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;
        _settings.ThemeMode = (AppThemeMode)Math.Clamp(AppThemeCombo.SelectedIndex, 0, 2);
        _settings.ColorPaletteName = GetSelectedPalette().Name;
        _settings.ShowShortcutHintsBar = ShowHintsBarSwitch.IsOn;
        _settings.PrimaryFont = string.IsNullOrWhiteSpace(PrimaryFontBox.Text) ? "AgentosUI" : PrimaryFontBox.Text.Trim();
        _settings.KhmerFallbackFont = string.IsNullOrWhiteSpace(KhmerFontBox.Text) ? "AgentosUI" : KhmerFontBox.Text.Trim();
        _settings.FontSize = double.IsNaN(FontSizeBox.Value) ? 12 : Math.Clamp(FontSizeBox.Value, 9, 22);
        _settings.KhmerLineHeight = double.IsNaN(KhmerLineHeightBox.Value) ? 1.45 : Math.Clamp(KhmerLineHeightBox.Value, 1.15, 2.0);
        _settings.DefaultArchiveFormat = (ArchiveFormat)Math.Clamp(DefaultFormatCombo.SelectedIndex, 0, 5);
        _settings.DefaultCompressionLevel = DefaultLevelCombo.SelectedIndex switch
        {
            0 => CompressionLevelOption.Store,
            1 => CompressionLevelOption.Fast,
            2 => CompressionLevelOption.Normal,
            3 => CompressionLevelOption.Maximum,
            _ => CompressionLevelOption.Ultra
        };
        _settings.Custom7zPath = Custom7zPathBox.Text.Trim();

        HardwareBindingFlags flags = HardwareBindingFlags.None;
        if (DefaultBiosCheck.IsChecked == true) flags |= HardwareBindingFlags.SystemBios;
        if (DefaultDiskCheck.IsChecked == true) flags |= HardwareBindingFlags.Disk;
        _settings.DefaultBindingFlags = flags;
        _settings.DefaultBackupAsBak = DefaultBakCheck.IsChecked == true;

        _settings.Save();
        Applied = true;
    }
}
