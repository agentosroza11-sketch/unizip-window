using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;

namespace UniZip.App.Dialogs;

public sealed partial class SettingsDialog : ContentDialog
{
    private readonly UniZipSettings _settings;
    private readonly nint _ownerHwnd;
    private bool _initializing = true;
    private string? _detected7zPath;

    public bool Applied { get; private set; }

    public SettingsDialog(UniZipSettings settings, nint ownerHwnd = 0, double hostWidth = 0, double hostHeight = 0)
    {
        InitializeComponent();
        _settings = settings;
        _ownerHwnd = ownerHwnd;

        if (hostWidth > 0)
        {
            double targetW = Math.Clamp(hostWidth - 64, 520, 860);
            DialogRootGrid.Width = targetW;
            SettingsNav.PaneDisplayMode = targetW < 700
                ? NavigationViewPaneDisplayMode.Top
                : NavigationViewPaneDisplayMode.Left;
        }
        if (hostHeight > 0)
        {
            DialogRootGrid.Height = Math.Clamp(hostHeight - 64, 440, 610);
        }

        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        string verText = ver != null
            ? $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}"
            : "1.4.0";
        AboutVersionText.Text = $"UniZip v{verText}";
        HeaderVersionText.Text = $"v{verText}";

        MachineIdPreviewBox.FontFamily = ThemeService.BuildMonoFontFamily();

        DefaultBiosCheck.Checked += (_, _) => UpdateMachineIdPreview();
        DefaultBiosCheck.Unchecked += (_, _) => UpdateMachineIdPreview();
        DefaultDiskCheck.Checked += (_, _) => UpdateMachineIdPreview();
        DefaultDiskCheck.Unchecked += (_, _) => UpdateMachineIdPreview();

        LoadValues(_settings);
        SettingsNav.SelectedItem = NavAppearanceItem;

        _initializing = false;
        ApplyLocalization();
        UpdateFontPreviewAndVerification();
        UpdateSevenZipStatus();
        UpdateMachineIdPreview();
    }

    private void LoadValues(UniZipSettings source)
    {
        LanguageCombo.SelectedIndex = source.Language == AppLanguage.Khmer ? 0 : 1;
        AppThemeCombo.SelectedIndex = (int)source.ThemeMode;

        ShowHintsBarSwitch.IsOn = source.ShowShortcutHintsBar;
        PrimaryFontBox.Text = string.IsNullOrWhiteSpace(source.PrimaryFont) ? UniZipSettings.DefaultPrimaryFont : source.PrimaryFont;
        KhmerFontBox.Text = string.IsNullOrWhiteSpace(source.KhmerFallbackFont) ? UniZipSettings.DefaultKhmerFont : source.KhmerFallbackFont;
        FontSizeBox.Value = source.FontSize < 9 ? UniZipSettings.DefaultFontSize : source.FontSize;
        KhmerLineHeightBox.Value = source.KhmerLineHeight < 1.15 ? UniZipSettings.DefaultKhmerLineHeight : source.KhmerLineHeight;

        DefaultFormatCombo.SelectedIndex = (int)source.DefaultArchiveFormat;
        DefaultLevelCombo.SelectedIndex = source.DefaultCompressionLevel switch
        {
            CompressionLevelOption.Store => 0,
            CompressionLevelOption.Fast => 1,
            CompressionLevelOption.Normal => 2,
            CompressionLevelOption.Maximum => 3,
            _ => 4
        };
        Custom7zPathBox.Text = source.Custom7zPath;

        DefaultBiosCheck.IsChecked = source.DefaultBindingFlags.HasFlag(HardwareBindingFlags.SystemBios);
        DefaultDiskCheck.IsChecked = source.DefaultBindingFlags.HasFlag(HardwareBindingFlags.Disk);
        DefaultBakCheck.IsChecked = source.DefaultBackupAsBak;
    }

    private void ApplyLocalization()
    {
        AppLanguage lang = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;

        TitleText.Text = LocalizationService.Get("SettingsTitle", lang);
        AutomationProperties.SetName(ModalCloseButton, LocalizationService.Get("CloseModal", lang));
        AutomationProperties.SetName(HeaderLangButton, LocalizationService.Get("SwitchLanguageA11y", lang));
        HeaderLangText.Text = LocalizationService.Get("LangButtonSidebar", lang);

        ApplyButton.Content = LocalizationService.Get("Apply", lang);
        CancelButton.Content = LocalizationService.Get("Cancel", lang);
        ResetDefaultsText.Text = LocalizationService.Get("BtnResetDefaults", lang);
        AutomationProperties.SetName(ResetDefaultsButton, LocalizationService.Get("BtnResetDefaults", lang));

        NavAppearanceItem.Content = LocalizationService.Get("NavAppearance", lang);
        NavFontsItem.Content = LocalizationService.Get("NavFonts", lang);
        NavArchiveItem.Content = LocalizationService.Get("NavArchive", lang);
        NavSecurityItem.Content = LocalizationService.Get("NavSecurity", lang);
        NavAboutItem.Content = LocalizationService.Get("NavAbout", lang);

        HeadingAppearance.Text = LocalizationService.Get("NavAppearance", lang);
        HeadingFonts.Text = LocalizationService.Get("NavFonts", lang);
        HeadingArchive.Text = LocalizationService.Get("NavArchive", lang);
        HeadingSecurity.Text = LocalizationService.Get("NavSecurity", lang);
        HeadingAbout.Text = LocalizationService.Get("NavAbout", lang);

        LblLanguage.Text = LocalizationService.Get("LblLanguage", lang);
        DescLanguage.Text = LocalizationService.Get("DescLanguage", lang);
        AutomationProperties.SetName(LanguageCombo, LblLanguage.Text);
        LblAppTheme.Text = LocalizationService.Get("LblAppTheme", lang);
        DescAppTheme.Text = LocalizationService.Get("DescAppTheme", lang);
        AutomationProperties.SetName(AppThemeCombo, LblAppTheme.Text);
        ThemeSystemItem.Content = LocalizationService.Get("ThemeSystem", lang);
        ThemeDarkItem.Content = LocalizationService.Get("ThemeDark", lang);
        ThemeLightItem.Content = LocalizationService.Get("ThemeLight", lang);
        LblHintsSwitch.Text = LocalizationService.Get("LblHintsSwitch", lang);
        DescHintsSwitch.Text = LocalizationService.Get("DescHintsSwitch", lang);
        ShowHintsBarSwitch.OnContent = LocalizationService.Get("SwitchOn", lang);
        ShowHintsBarSwitch.OffContent = LocalizationService.Get("SwitchOff", lang);
        AutomationProperties.SetName(ShowHintsBarSwitch, LocalizationService.Get("LblHintsSwitch", lang));

        LblPrimaryFont.Text = LocalizationService.Get("LblPrimaryFont", lang);
        DescPrimaryFont.Text = LocalizationService.Get("DescPrimaryFont", lang);
        AutomationProperties.SetName(PrimaryFontBox, LblPrimaryFont.Text);
        LblKhmerFont.Text = LocalizationService.Get("LblKhmerFont", lang);
        DescKhmerFont.Text = LocalizationService.Get("DescKhmerFont", lang);
        AutomationProperties.SetName(KhmerFontBox, LblKhmerFont.Text);
        LblFontMetrics.Text = LocalizationService.Get("LblFontMetrics", lang);
        DescFontMetrics.Text = LocalizationService.Get("DescFontMetrics", lang);
        FontSizeBox.Header = LocalizationService.Get("LblFontSize", lang);
        KhmerLineHeightBox.Header = LocalizationService.Get("LblKhmerLineHeight", lang);
        LblKhmerPreview.Text = LocalizationService.Get("LblKhmerPreview", lang);

        LblDefaultFormat.Text = LocalizationService.Get("LblDefaultFormat", lang);
        DescDefaultFormat.Text = LocalizationService.Get("DescDefaultFormat", lang);
        AutomationProperties.SetName(DefaultFormatCombo, LblDefaultFormat.Text);
        LblDefaultLevel.Text = LocalizationService.Get("LblDefaultLevel", lang);
        DescDefaultLevel.Text = LocalizationService.Get("DescDefaultLevel", lang);
        AutomationProperties.SetName(DefaultLevelCombo, LblDefaultLevel.Text);
        LblCustom7z.Text = LocalizationService.Get("LblCustom7z", lang);
        DescCustom7z.Text = LocalizationService.Get("DescCustom7z", lang);
        AutomationProperties.SetName(Custom7zPathBox, LblCustom7z.Text);
        Browse7zBtn.Content = LocalizationService.Get("BrowseBtn", lang);
        UpdateSevenZipStatus();

        LblDefaultBinding.Text = LocalizationService.Get("LblDefaultBinding", lang);
        DescDefaultBinding.Text = LocalizationService.Get("DescDefaultBinding", lang);
        DefaultBiosCheck.Content = LocalizationService.Get("ChkBios", lang);
        DefaultDiskCheck.Content = LocalizationService.Get("ChkDisk", lang);
        DefaultBakCheck.Content = LocalizationService.Get("ChkBackupBak", lang);
        LblThisPcId.Text = LocalizationService.Get("LblThisPcId", lang);
        DescThisPcId.Text = LocalizationService.Get("DescThisPcId", lang);
        AutomationProperties.SetName(MachineIdPreviewBox, LblThisPcId.Text);
        CopyMachineIdBtn.Content = LocalizationService.Get("Copy", lang);

        AboutDescText.Text = LocalizationService.Get("AboutDesc", lang);
        CopyrightLine1Text.Text = LocalizationService.Get("CopyrightLine1", lang);
        CopyrightLine2Text.Text = LocalizationService.Get("CopyrightLine2", lang);

        UpdateFontPreviewAndVerification();
    }

    private void UpdateSevenZipStatus()
    {
        if (SevenZipStatusBar == null) return;
        AppLanguage lang = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;
        var archiveSvc = new ArchiveService(Custom7zPathBox.Text.Trim());
        _detected7zPath = archiveSvc.FindSevenZipExecutable();
        SevenZipStatusBar.Severity = _detected7zPath != null ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        SevenZipStatusBar.Title = LocalizationService.Get("SevenZipTitle", lang);
        SevenZipStatusBar.Message = _detected7zPath != null
            ? $"{LocalizationService.Get("SevenZipFoundPrefix", lang)} {_detected7zPath}"
            : LocalizationService.Get("SevenZipMissingMsg", lang);
    }

    private void UpdateFontPreviewAndVerification()
    {
        if (KhmerSamplePreviewText == null || KhmerGlyphInfoBar == null) return;

        string primary = string.IsNullOrWhiteSpace(PrimaryFontBox.Text) ? UniZipSettings.DefaultPrimaryFont : PrimaryFontBox.Text.Trim();
        string fallback = string.IsNullOrWhiteSpace(KhmerFontBox.Text) ? UniZipSettings.DefaultKhmerFont : KhmerFontBox.Text.Trim();
        double size = double.IsNaN(FontSizeBox.Value) ? UniZipSettings.DefaultFontSize : Math.Clamp(FontSizeBox.Value, 9, 22);
        double lh = double.IsNaN(KhmerLineHeightBox.Value) ? UniZipSettings.DefaultKhmerLineHeight : Math.Clamp(KhmerLineHeightBox.Value, 1.15, 2.0);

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

    private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (AppearancePanel == null) return;
        string? tag = (args.SelectedItem as NavigationViewItem)?.Tag?.ToString();
        AppearancePanel.Visibility = tag == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        FontsPanel.Visibility = tag == "Fonts" ? Visibility.Visible : Visibility.Collapsed;
        ArchivePanel.Visibility = tag == "Archive" ? Visibility.Visible : Visibility.Collapsed;
        SecurityPanel.Visibility = tag == "Security" ? Visibility.Visible : Visibility.Collapsed;
        AboutPanel.Visibility = tag == "About" ? Visibility.Visible : Visibility.Collapsed;
        ContentScrollViewer?.ChangeView(null, 0, null, disableAnimation: true);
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

    private void OnCustom7zPathChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing) return;
        UpdateSevenZipStatus();
    }

    private async void OnBrowse7zClick(object sender, RoutedEventArgs e)
    {
        if (_ownerHwnd == 0) return;
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".exe");
        InitializeWithWindow.Initialize(picker, _ownerHwnd);
        var file = await picker.PickSingleFileAsync();
        if (file != null)
        {
            Custom7zPathBox.Text = file.Path;
            UpdateSevenZipStatus();
        }
    }

    private async void OnCopyMachineIdClick(object sender, RoutedEventArgs e)
    {
        var dp = new DataPackage();
        dp.SetText(MachineIdPreviewBox.Text);
        Clipboard.SetContent(dp);

        AppLanguage lang = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;
        CopyMachineIdBtn.Content = LocalizationService.Get("Copied", lang);
        await Task.Delay(1800);
        if (IsLoaded)
            CopyMachineIdBtn.Content = LocalizationService.Get("Copy", lang);
    }

    private void OnResetDefaultsClick(object sender, RoutedEventArgs e)
    {
        _initializing = true;
        LoadValues(new UniZipSettings());
        _initializing = false;
        RequestedTheme = ElementTheme.Default;
        ApplyLocalization();
        UpdateFontPreviewAndVerification();
        UpdateSevenZipStatus();
        UpdateMachineIdPreview();
    }

    private void OnDialogKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Hide();
        }
    }

    private void OnModalCloseClick(object sender, RoutedEventArgs e) => Hide();

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        _settings.Language = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;
        _settings.ThemeMode = (AppThemeMode)Math.Clamp(AppThemeCombo.SelectedIndex, 0, 2);
        _settings.ShowShortcutHintsBar = ShowHintsBarSwitch.IsOn;
        _settings.PrimaryFont = string.IsNullOrWhiteSpace(PrimaryFontBox.Text) ? UniZipSettings.DefaultPrimaryFont : PrimaryFontBox.Text.Trim();
        _settings.KhmerFallbackFont = string.IsNullOrWhiteSpace(KhmerFontBox.Text) ? UniZipSettings.DefaultKhmerFont : KhmerFontBox.Text.Trim();
        _settings.FontSize = double.IsNaN(FontSizeBox.Value) ? UniZipSettings.DefaultFontSize : Math.Clamp(FontSizeBox.Value, 9, 22);
        _settings.KhmerLineHeight = double.IsNaN(KhmerLineHeightBox.Value) ? UniZipSettings.DefaultKhmerLineHeight : Math.Clamp(KhmerLineHeightBox.Value, 1.15, 2.0);
        _settings.TypographyDefaultsVersion = UniZipSettings.CurrentTypographyDefaultsVersion;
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
        Hide();
    }
}
