using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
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
            DialogRootGrid.MinWidth = Math.Clamp(hostWidth - 96, 380, 560);
        }
        if (hostHeight > 0)
        {
            DialogRootGrid.MaxHeight = Math.Clamp(hostHeight - 130, 380, 580);
        }

        var ver = Assembly.GetExecutingAssembly().GetName().Version;
        string verText = ver != null
            ? $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}"
            : "1.5.0";
        AboutVersionText.Text = $"UniZip v{verText}";

        MachineIdPreviewBox.FontFamily = ThemeService.BuildMonoFontFamily();

        DefaultBiosCheck.Checked += (_, _) => UpdateMachineIdPreview();
        DefaultBiosCheck.Unchecked += (_, _) => UpdateMachineIdPreview();
        DefaultDiskCheck.Checked += (_, _) => UpdateMachineIdPreview();
        DefaultDiskCheck.Unchecked += (_, _) => UpdateMachineIdPreview();

        LoadValues(_settings);

        _initializing = false;
        ApplyLocalizedText();
        UpdateTypographyPreview();
        UpdateSevenZipStatus();
        UpdateMachineIdPreview();
    }

    private void LoadValues(UniZipSettings source)
    {
        source.NormalizeTypography();

        LanguageCombo.SelectedIndex = source.Language == AppLanguage.Khmer ? 0 : 1;
        AppThemeCombo.SelectedIndex = (int)source.ThemeMode;
        ShowHintsBarSwitch.IsOn = source.ShowShortcutHintsBar;

        SetEditableComboValue(PrimaryFontCombo, source.PrimaryFont);
        SetEditableComboValue(KhmerFontCombo, source.KhmerFallbackFont);
        FontSizeBox.Value = source.FontSize;
        KhmerLineHeightBox.Value = source.KhmerLineHeight;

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

    private static void SetEditableComboValue(ComboBox combo, string value)
    {
        string target = value.Trim();
        int matchIdx = -1;
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ComboBoxItem item &&
                string.Equals(item.Content?.ToString(), target, StringComparison.OrdinalIgnoreCase))
            {
                matchIdx = i;
                break;
            }
        }
        combo.SelectedIndex = matchIdx;
        combo.Text = target;
    }

    private static string GetEditableComboValue(ComboBox combo, string fallback)
    {
        string? text = combo.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(text))
            return text;
        if (combo.SelectedItem is ComboBoxItem item && !string.IsNullOrWhiteSpace(item.Content?.ToString()))
            return item.Content.ToString()!.Trim();
        return fallback;
    }

    private void ApplyLocalizedText()
    {
        AppLanguage lang = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;

        DialogTitleText.Text = LocalizationService.Get("SettingsTitle", lang);
        PrimaryButtonText = LocalizationService.Get("Apply", lang);
        CloseButtonText = LocalizationService.Get("Cancel", lang);
        AutomationProperties.SetName(SettingsModalCloseButton, LocalizationService.Get("CloseModal", lang));

        TabAppearance.Text = LocalizationService.Get("NavAppearance", lang);
        TabArchive.Text = LocalizationService.Get("NavArchive", lang);
        TabSecurity.Text = LocalizationService.Get("NavSecurity", lang);
        TabAbout.Text = LocalizationService.Get("NavAbout", lang);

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
        AutomationProperties.SetName(ShowHintsBarSwitch, LblHintsSwitch.Text);

        TypographySectionHeading.Text = LocalizationService.Get("TypographySectionTitle", lang);
        LblPrimaryFont.Text = LocalizationService.Get("LblPrimaryFontShort", lang);
        LblKhmerFont.Text = LocalizationService.Get("LblKhmerFontShort", lang);
        LblFontSize.Text = LocalizationService.Get("LblFontSize", lang);
        LblLineHeight.Text = LocalizationService.Get("LblLineHeight", lang);
        AutomationProperties.SetName(PrimaryFontCombo, LblPrimaryFont.Text);
        AutomationProperties.SetName(KhmerFontCombo, LblKhmerFont.Text);
        AutomationProperties.SetName(FontSizeBox, LblFontSize.Text);
        AutomationProperties.SetName(KhmerLineHeightBox, LblLineHeight.Text);
        TypographyPreviewText.Text = LocalizationService.Get("TypographyPreviewSample", lang);
        ResetTypographyButton.Content = LocalizationService.Get("BtnResetTypography", lang);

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
        ResetAllDefaultsButton.Content = LocalizationService.Get("BtnResetDefaults", lang);

        UpdateTypographyPreview();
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

    private void UpdateTypographyPreview()
    {
        if (TypographyPreviewText == null || TypographySummaryText == null) return;

        string primary = GetEditableComboValue(PrimaryFontCombo, UniZipSettings.DefaultPrimaryFont);
        string khmer = GetEditableComboValue(KhmerFontCombo, UniZipSettings.DefaultKhmerFont);
        double size = double.IsNaN(FontSizeBox.Value) ? UniZipSettings.DefaultFontSize : Math.Clamp(FontSizeBox.Value, 8.0, 24.0);
        double mult = double.IsNaN(KhmerLineHeightBox.Value) ? UniZipSettings.DefaultKhmerLineHeight : Math.Clamp(KhmerLineHeightBox.Value, 1.0, 2.2);
        double lineHeight = Math.Round(size * mult, 2);

        var previewSettings = new UniZipSettings
        {
            PrimaryFont = primary,
            KhmerFallbackFont = khmer,
            FontSize = size,
            KhmerLineHeight = mult
        };

        TypographyPreviewText.FontFamily = ThemeService.BuildUiFontFamily(previewSettings);
        TypographyPreviewText.FontSize = size;
        TypographyPreviewText.LineHeight = lineHeight;

        TypographySummaryText.Text =
            $"Primary: {primary} • Khmer: {khmer} • Size: {size:0.#} • Line Height: {mult:0.##} ({lineHeight:0.##}px)";

        var check = FontVerificationService.VerifyKhmerCoverage(primary, khmer);
        AppLanguage lang = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;
        KhmerCoverageText.Text = check.AllCovered
            ? (lang == AppLanguage.Khmer
                ? $"✓ ផ្ទៀងផ្ទាត់ពុម្ពអក្សរ {check.FontName} ពេញលេញ (ក U+1780, ្ U+17D2, ែ U+17C2, ០ U+17E0)"
                : $"✓ Verified {check.FontName} Khmer Unicode & Coeng coverage")
            : (lang == AppLanguage.Khmer
                ? "✓ ប្រើពុម្ពអក្សរខ្មែរបង្កប់ AgentosUI ជាជំនួយ"
                : "✓ Bundled AgentosUI Khmer fallback active");
    }

    private void UpdateMachineIdPreview()
    {
        HardwareBindingFlags flags = HardwareBindingFlags.None;
        if (DefaultBiosCheck.IsChecked == true) flags |= HardwareBindingFlags.SystemBios;
        if (DefaultDiskCheck.IsChecked == true) flags |= HardwareBindingFlags.Disk;
        MachineIdPreviewBox.Text = HardwareIdService.GetMachineId(flags);
    }

    private void SettingsSelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (AppearancePanel == null) return;
        string? tag = sender.SelectedItem?.Tag?.ToString();
        AppearancePanel.Visibility = tag == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        ArchivePanel.Visibility = tag == "Archive" ? Visibility.Visible : Visibility.Collapsed;
        SecurityPanel.Visibility = tag == "Security" ? Visibility.Visible : Visibility.Collapsed;
        AboutPanel.Visibility = tag == "About" ? Visibility.Visible : Visibility.Collapsed;
        ContentScrollViewer?.ChangeView(null, 0, null, disableAnimation: true);
    }

    private void OnLanguageComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        ApplyLocalizedText();
    }

    private void OnAppThemeComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        ElementTheme nextTheme = AppThemeCombo.SelectedIndex switch
        {
            1 => ElementTheme.Dark,
            2 => ElementTheme.Light,
            _ => ElementTheme.Default
        };
        RequestedTheme = nextTheme;
        DialogRootGrid.RequestedTheme = nextTheme;
    }

    private void OnFontComboChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;
        if (sender is ComboBox combo && combo.SelectedItem is ComboBoxItem item && item.Content is string text)
        {
            combo.Text = text;
        }
        UpdateTypographyPreview();
    }

    private void OnFontComboTextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs args)
    {
        if (_initializing) return;
        sender.Text = args.Text;
        UpdateTypographyPreview();
    }

    private void OnFontComboLostFocus(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        UpdateTypographyPreview();
    }

    private void OnFontMetricChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_initializing) return;
        UpdateTypographyPreview();
    }

    private void OnResetTypographyClick(object sender, RoutedEventArgs e)
    {
        _initializing = true;
        SetEditableComboValue(PrimaryFontCombo, UniZipSettings.DefaultPrimaryFont);
        SetEditableComboValue(KhmerFontCombo, UniZipSettings.DefaultKhmerFont);
        FontSizeBox.Value = UniZipSettings.DefaultFontSize;
        KhmerLineHeightBox.Value = UniZipSettings.DefaultKhmerLineHeight;
        _initializing = false;
        UpdateTypographyPreview();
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

    private void OnResetAllDefaultsClick(object sender, RoutedEventArgs e)
    {
        _initializing = true;
        LoadValues(new UniZipSettings());
        _initializing = false;
        RequestedTheme = ElementTheme.Default;
        DialogRootGrid.RequestedTheme = ElementTheme.Default;
        ApplyLocalizedText();
        UpdateTypographyPreview();
        UpdateSevenZipStatus();
        UpdateMachineIdPreview();
    }

    private void ModalCloseButton_Click(object sender, RoutedEventArgs e) => Hide();

    private void SettingsDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        _settings.Language = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Khmer : AppLanguage.English;
        _settings.ThemeMode = (AppThemeMode)Math.Clamp(AppThemeCombo.SelectedIndex, 0, 2);
        _settings.ShowShortcutHintsBar = ShowHintsBarSwitch.IsOn;
        _settings.PrimaryFont = GetEditableComboValue(PrimaryFontCombo, UniZipSettings.DefaultPrimaryFont);
        _settings.KhmerFallbackFont = GetEditableComboValue(KhmerFontCombo, UniZipSettings.DefaultKhmerFont);
        _settings.FontSize = double.IsNaN(FontSizeBox.Value) ? UniZipSettings.DefaultFontSize : Math.Clamp(FontSizeBox.Value, 8.0, 24.0);
        _settings.KhmerLineHeight = double.IsNaN(KhmerLineHeightBox.Value) ? UniZipSettings.DefaultKhmerLineHeight : Math.Clamp(KhmerLineHeightBox.Value, 1.0, 2.2);
        _settings.TypographyDefaultsVersion = UniZipSettings.CurrentTypographyDefaultsVersion;
        _settings.NormalizeTypography();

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
