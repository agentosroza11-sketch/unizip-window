using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.ApplicationModel.DataTransfer;

namespace UniZip.App.Dialogs;

public sealed partial class SettingsDialog : ContentDialog
{
    private readonly UniZipSettings _settings;
    private bool _initializing = true;

    public bool Applied { get; private set; }

    public SettingsDialog(UniZipSettings settings)
    {
        InitializeComponent();
        _settings = settings;

        LoadValues();
        _initializing = false;
        ApplyLocalization();
        UpdateMachineIdPreview();
    }

    private void LoadValues()
    {
        LanguageCombo.SelectedIndex = _settings.Language == AppLanguage.Khmer ? 0 : 1;
        AppThemeCombo.SelectedIndex = (int)_settings.ThemeMode;

        ShowHintsBarSwitch.IsOn = _settings.ShowShortcutHintsBar;
        PrimaryFontBox.Text = string.IsNullOrWhiteSpace(_settings.PrimaryFont) ? "AgentosUI" : _settings.PrimaryFont;
        KhmerFontBox.Text = string.IsNullOrWhiteSpace(_settings.KhmerFallbackFont) ? "AgentosUI" : _settings.KhmerFallbackFont;
        FontSizeBox.Value = _settings.FontSize <= 0 ? 10 : _settings.FontSize;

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
        string? sz = archiveSvc.FindSevenZipExecutable();
        SevenZipStatusBar.Severity = sz != null ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        SevenZipStatusBar.Message = sz != null
            ? $"Detected 7z.exe at: {sz}"
            : "7z.exe not found — using built-in SharpCompress & .UZP/SFX engines.";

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
        ThemeSystemItem.Content = LocalizationService.Get("ThemeSystem", lang);
        ThemeDarkItem.Content = LocalizationService.Get("ThemeDark", lang);
        ThemeLightItem.Content = LocalizationService.Get("ThemeLight", lang);
        ShowHintsBarSwitch.Header = LocalizationService.Get("LblHintsSwitch", lang);
        ShowHintsBarSwitch.OnContent = LocalizationService.Get("SwitchOn", lang);
        ShowHintsBarSwitch.OffContent = LocalizationService.Get("SwitchOff", lang);
        LblPrimaryFont.Text = LocalizationService.Get("LblPrimaryFont", lang);
        LblKhmerFont.Text = LocalizationService.Get("LblKhmerFont", lang);
        FontSizeBox.Header = LocalizationService.Get("LblFontSize", lang);
        KhmerGlyphInfoBar.Title = LocalizationService.Get("KhmerInfoTitle", lang);
        KhmerGlyphInfoBar.Message = LocalizationService.Get("KhmerInfoMsg", lang);
        LblDefaultFormat.Text = LocalizationService.Get("LblDefaultFormat", lang);
        LblDefaultLevel.Text = LocalizationService.Get("LblDefaultLevel", lang);
        LblCustom7z.Text = LocalizationService.Get("LblCustom7z", lang);
        SevenZipStatusBar.Title = LocalizationService.Get("SevenZipTitle", lang);
        LblDefaultBinding.Text = LocalizationService.Get("LblDefaultBinding", lang);
        DefaultBiosCheck.Content = LocalizationService.Get("ChkBios", lang);
        DefaultDiskCheck.Content = LocalizationService.Get("ChkDisk", lang);
        DefaultBakCheck.Content = LocalizationService.Get("ChkBackupBak", lang);
        LblThisPcId.Text = LocalizationService.Get("LblThisPcId", lang);
        CopyMachineIdBtn.Content = LocalizationService.Get("Copy", lang);
        AboutDescText.Text = LocalizationService.Get("AboutDesc", lang);
        CopyrightLine1Text.Text = LocalizationService.Get("CopyrightLine1", lang);
        CopyrightLine2Text.Text = LocalizationService.Get("CopyrightLine2", lang);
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
        _settings.ShowShortcutHintsBar = ShowHintsBarSwitch.IsOn;
        _settings.PrimaryFont = string.IsNullOrWhiteSpace(PrimaryFontBox.Text) ? "AgentosUI" : PrimaryFontBox.Text.Trim();
        _settings.KhmerFallbackFont = string.IsNullOrWhiteSpace(KhmerFontBox.Text) ? "AgentosUI" : KhmerFontBox.Text.Trim();
        _settings.FontSize = double.IsNaN(FontSizeBox.Value) ? 10 : FontSizeBox.Value;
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
