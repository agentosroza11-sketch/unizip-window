using System.Collections.ObjectModel;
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

public sealed partial class EncryptorDialogView : UserControl
{
    private readonly nint _ownerHwnd;
    private readonly UniZipSettings _settings;
    private readonly ObservableCollection<string> _files = [];
    private string? _lastCreatedExePath;
    private CancellationTokenSource? _convertToastCts;
    private CancellationTokenSource? _keygenToastCts;

    private bool _isConverting;

    public event EventHandler? CloseRequested;
    public event EventHandler? ActionBarStateChanged;
    public FrameworkElement TitleBarDragRegion => DragRegion;

    public string PrimaryActionText
    {
        get
        {
            if (ModeTabs?.SelectedItem == ConvertTabItem)
                return LocalizationService.Get("BtnConvertEncrypt", _settings.Language);
            if (ModeTabs?.SelectedItem == CreatePasswordTabItem)
                return LocalizationService.Get("BtnCreateOpenPw", _settings.Language);
            return string.Empty;
        }
    }

    public bool IsPrimaryActionEnabled => !_isConverting;

    public string SecondaryActionText =>
        (ModeTabs?.SelectedItem == ConvertTabItem && !string.IsNullOrWhiteSpace(_lastCreatedExePath))
            ? LocalizationService.Get("BtnTestExe", _settings.Language)
            : string.Empty;

    public EncryptorDialogView(
        nint ownerHwnd,
        UniZipSettings settings,
        IEnumerable<string>? preselectedFiles = null,
        bool openPasswordTabFirst = false,
        bool isStandaloneWindow = false,
        double hostWidth = 0,
        double hostHeight = 0)
    {
        InitializeComponent();
        _ownerHwnd = ownerHwnd;
        _settings = settings;

        FontFamily = ThemeService.BuildUiFontFamily(settings);

        if (isStandaloneWindow)
        {
            HeaderGrid.Margin = new Thickness(20, 14, 14, 0);
            ModeTabs.Margin = new Thickness(16, 0, 16, 0);
            BodyHostGrid.Margin = new Thickness(20, 0, 14, 4);
            StandaloneFooterBorder.Visibility = Visibility.Visible;
        }
        else
        {
            RootPanel.MinWidth = hostWidth > 0 ? Math.Clamp(hostWidth - 110, 480, 650) : 620;
            RootPanel.MaxHeight = hostHeight > 0 ? Math.Clamp(hostHeight - 150, 360, 560) : 540;
            StandaloneFooterBorder.Visibility = Visibility.Collapsed;
        }

        AppLanguage lang = settings.Language;
        TitleText.Text = LocalizationService.Get("EncryptorTitle", lang);
        AutomationProperties.SetName(ModalCloseButton, LocalizationService.Get("CloseModal", lang));
        FooterCloseBtn.Content = LocalizationService.Get("CloseModal", lang);
        ConvertTabItem.Text = LocalizationService.Get("TabConvert", lang);
        CreatePasswordTabItem.Text = LocalizationService.Get("TabCreatePw", lang);
        SecurityConfigTabItem.Text = LocalizationService.Get("TabSecurityCfg", lang);
        AddFilesBtn.Content = LocalizationService.Get("BtnChooseFiles", lang);
        AddFolderBtn.Content = LocalizationService.Get("BtnAddFolder", lang);
        RemoveSelectedBtn.Content = LocalizationService.Get("BtnRemoveSelected", lang);
        LaunchCreatedExeButton.Content = LocalizationService.Get("BtnTestExe", lang);
        ConvertAndEncryptBtn.Content = LocalizationService.Get("BtnConvertEncrypt", lang);
        EncryptionKeyBox.Header = LocalizationService.Get("LblEncKey", lang);
        ProductIdBox.Header = LocalizationService.Get("LblProductId", lang);
        BackupBakCheck.Content = LocalizationService.Get("ChkBackupShort", lang);
        LblEncMode.Text = LocalizationService.Get("LblEncMode", lang);
        ModeNonPcRadio.Content = LocalizationService.Get("ModeNonPc", lang);
        ModePcBindingRadio.Content = LocalizationService.Get("ModePcBinding", lang);
        ModeFileToExeRadio.Content = LocalizationService.Get("ModeFileToExe", lang);
        ModeOneTimeRadio.Content = LocalizationService.Get("ModeOneTime", lang);
        LblBindingCard.Text = LocalizationService.Get("LblBindingCard", lang);
        BindBiosCheck.Content = LocalizationService.Get("ChkBiosShort", lang);
        BindDiskCheck.Content = LocalizationService.Get("ChkDiskShort", lang);
        OutputExeBox.Header = LocalizationService.Get("LblOutputExe", lang);
        BrowseOutputExeBtn.Content = LocalizationService.Get("BrowseBtn", lang);
        IconPathBox.Header = LocalizationService.Get("LblOutputIcon", lang);
        SelectIconBtn.Content = LocalizationService.Get("SelectBtn", lang);
        DefaultIconBtn.Content = LocalizationService.Get("BtnDefaultIcon", lang);
        KeygenHeadingText.Text = LocalizationService.Get("KeygenHeading", lang);
        KeygenEncryptionKeyBox.Header = LocalizationService.Get("KeygenKeyHeader", lang);
        KeygenMachineIdBox.Header = LocalizationService.Get("KeygenFileIdHeader", lang);
        UseThisPcIdBtn.Content = LocalizationService.Get("BtnUseThisPc", lang);
        EnableLimitCheck.Content = LocalizationService.Get("ChkEnableLimit", lang);
        MaxOpensBox.Header = LocalizationService.Get("LblMaxOpens", lang);
        ExpiryDatePicker.Header = LocalizationService.Get("LblExpiryDate", lang);
        KeygenHintText.Text = LocalizationService.Get("KeygenHint", lang);
        CreateOpenPwBtn.Content = LocalizationService.Get("BtnCreateOpenPw", lang);
        LblOpenPwResult.Text = LocalizationService.Get("LblOpenPwResult", lang);
        CopyGeneratedPwBtn.Content = LocalizationService.Get("Copy", lang);
        DialogTitleBox.Header = LocalizationService.Get("LblDialogTitle", lang);
        DialogHintBox.Header = LocalizationService.Get("LblDialogHint", lang);
        LblHwDiag.Text = LocalizationService.Get("LblHwDiag", lang);

        var monoFont = ThemeService.BuildMonoFontFamily();
        CurrentPcIdHint.FontFamily = monoFont;
        KeygenMachineIdBox.FontFamily = monoFont;
        GeneratedPasswordBox.FontFamily = monoFont;
        HardwareDetailsText.FontFamily = monoFont;

        FileListView.ItemsSource = _files;
        if (preselectedFiles != null)
        {
            foreach (string f in preselectedFiles)
            {
                if (File.Exists(f) || Directory.Exists(f))
                    _files.Add(f);
            }
        }

        BindBiosCheck.IsChecked = settings.DefaultBindingFlags.HasFlag(HardwareBindingFlags.SystemBios);
        BindDiskCheck.IsChecked = settings.DefaultBindingFlags.HasFlag(HardwareBindingFlags.Disk);
        BackupBakCheck.IsChecked = settings.DefaultBackupAsBak;
        ExpiryDatePicker.Date = DateTimeOffset.Now.AddDays(30);

        if (_files.Count > 0)
        {
            OutputExeBox.Text = BuildDefaultOutputExePath(_files[0]);
        }

        if (openPasswordTabFirst)
        {
            ModeTabs.SelectedItem = CreatePasswordTabItem;
        }

        UpdatePcIdHint();
        LoadHardwareDiagnostics();
        UpdateFooterForActiveTab();
    }

    private static string BuildDefaultOutputExePath(string firstInput)
    {
        string trimmed = firstInput.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string dir = Path.GetDirectoryName(trimmed) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        string baseName = Directory.Exists(firstInput)
            ? Path.GetFileName(trimmed)
            : Path.GetFileNameWithoutExtension(trimmed);
        if (string.IsNullOrWhiteSpace(baseName)) baseName = "Protected";
        return Path.Combine(dir, $"{baseName}_protected.exe");
    }

    private void OnViewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private HardwareBindingFlags GetSelectedBindingFlags()
    {
        HardwareBindingFlags flags = HardwareBindingFlags.None;
        if (BindBiosCheck?.IsChecked == true) flags |= HardwareBindingFlags.SystemBios;
        if (BindDiskCheck?.IsChecked == true) flags |= HardwareBindingFlags.Disk;
        return flags;
    }

    private EncryptionMode GetSelectedMode()
    {
        if (ModeNonPcRadio.IsChecked == true) return EncryptionMode.NonPcBinding;
        if (ModeFileToExeRadio.IsChecked == true) return EncryptionMode.FileToExeNoPassword;
        if (ModeOneTimeRadio.IsChecked == true) return EncryptionMode.OneTimeSameKeyProductId;
        return EncryptionMode.PcBinding;
    }

    private void UpdatePcIdHint()
    {
        if (CurrentPcIdHint == null) return;
        string id = HardwareIdService.GetMachineId(GetSelectedBindingFlags());
        string prefix = LocalizationService.Get("LblThisPcIdShort", _settings.Language);
        CurrentPcIdHint.Text = $"{prefix} {id}";
    }

    private void LoadHardwareDiagnostics()
    {
        var hw = HardwareIdService.GetRawHardwareDetails();
        HardwareDetailsText.Text =
            $"BIOS Serial : {(string.IsNullOrEmpty(hw.BiosSerial) ? "(default)" : hw.BiosSerial)}\n" +
            $"Board Serial: {(string.IsNullOrEmpty(hw.BoardSerial) ? "(default)" : hw.BoardSerial)}\n" +
            $"System UUID : {(string.IsNullOrEmpty(hw.SystemUuid) ? "(default)" : hw.SystemUuid)}\n" +
            $"Disk Serial : {(string.IsNullOrEmpty(hw.DiskSerial) ? "(default)" : hw.DiskSerial)}";
    }

    private void UpdateFooterForActiveTab()
    {
        if (ConvertAndEncryptBtn == null || CreateOpenPwBtn == null || LaunchCreatedExeButton == null) return;
        bool isConvert = ModeTabs.SelectedItem == ConvertTabItem;
        bool isKeygen = ModeTabs.SelectedItem == CreatePasswordTabItem;

        ConvertAndEncryptBtn.Visibility = isConvert ? Visibility.Visible : Visibility.Collapsed;
        LaunchCreatedExeButton.Visibility = (isConvert && !string.IsNullOrWhiteSpace(_lastCreatedExePath))
            ? Visibility.Visible
            : Visibility.Collapsed;
        CreateOpenPwBtn.Visibility = isKeygen ? Visibility.Visible : Visibility.Collapsed;
        ActionBarStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task InvokePrimaryActionAsync()
    {
        if (ModeTabs.SelectedItem == ConvertTabItem)
            await RunConvertAndEncryptAsync();
        else if (ModeTabs.SelectedItem == CreatePasswordTabItem)
            GenerateOpenPassword();
    }

    public void InvokeSecondaryAction() => LaunchCreatedExe();

    private void OnTabSelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (ConvertPanel == null) return;
        ConvertPanel.Visibility = sender.SelectedItem == ConvertTabItem ? Visibility.Visible : Visibility.Collapsed;
        CreatePasswordPanel.Visibility = sender.SelectedItem == CreatePasswordTabItem ? Visibility.Visible : Visibility.Collapsed;
        SecurityConfigPanel.Visibility = sender.SelectedItem == SecurityConfigTabItem ? Visibility.Visible : Visibility.Collapsed;

        if (sender.SelectedItem == CreatePasswordTabItem && !string.IsNullOrWhiteSpace(EncryptionKeyBox.Text))
            KeygenEncryptionKeyBox.Text = EncryptionKeyBox.Text;

        UpdateFooterForActiveTab();
    }

    private void OnModeChanged(object sender, RoutedEventArgs e)
    {
        if (HardwareBindingCard == null) return;
        var mode = GetSelectedMode();
        HardwareBindingCard.Opacity = (mode == EncryptionMode.PcBinding || mode == EncryptionMode.OneTimeSameKeyProductId) ? 1.0 : 0.55;
    }

    private void OnBindingChanged(object sender, RoutedEventArgs e) => UpdatePcIdHint();

    private async void OnAddFilesClick(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, _ownerHwnd);
        var picked = await picker.PickMultipleFilesAsync();
        if (picked == null || picked.Count == 0) return;

        foreach (var f in picked)
        {
            if (!_files.Contains(f.Path))
                _files.Add(f.Path);
        }

        if (string.IsNullOrWhiteSpace(OutputExeBox.Text) && _files.Count > 0)
            OutputExeBox.Text = BuildDefaultOutputExePath(_files[0]);
    }

    private async void OnAddFolderClick(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, _ownerHwnd);
        var folder = await picker.PickSingleFolderAsync();
        if (folder == null) return;

        if (!_files.Contains(folder.Path))
            _files.Add(folder.Path);

        if (string.IsNullOrWhiteSpace(OutputExeBox.Text))
        {
            string dir = Path.GetDirectoryName(folder.Path) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string baseName = Path.GetFileName(folder.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            OutputExeBox.Text = Path.Combine(dir, $"{baseName}_protected.exe");
        }
    }

    private void OnRemoveSelectedClick(object sender, RoutedEventArgs e)
    {
        var selected = FileListView.SelectedItems.OfType<string>().ToList();
        foreach (string item in selected)
            _files.Remove(item);
    }

    private async void OnBrowseOutputExeClick(object sender, RoutedEventArgs e)
    {
        var picker = new FileSavePicker();
        picker.FileTypeChoices.Add("Executable Package", [".exe"]);
        picker.SuggestedFileName = "protected_package";
        InitializeWithWindow.Initialize(picker, _ownerHwnd);
        var file = await picker.PickSaveFileAsync();
        if (file != null)
            OutputExeBox.Text = file.Path;
    }

    private async void OnSelectIconClick(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".ico");
        InitializeWithWindow.Initialize(picker, _ownerHwnd);
        var file = await picker.PickSingleFileAsync();
        if (file != null)
            IconPathBox.Text = file.Path;
    }

    private void OnLoadDefaultIconClick(object sender, RoutedEventArgs e) => IconPathBox.Text = string.Empty;

    private async void OnConvertAndEncryptClick(object sender, RoutedEventArgs e)
        => await RunConvertAndEncryptAsync();

    public async Task RunConvertAndEncryptAsync()
    {
        if (_isConverting) return;
        if (_files.Count == 0)
        {
            ShowConvertStatus(InfoBarSeverity.Warning, LocalizationService.Get("ValEncryptSelectFile", _settings.Language));
            return;
        }

        string outputPath = OutputExeBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            outputPath = BuildDefaultOutputExePath(_files[0]);
            OutputExeBox.Text = outputPath;
        }

        var opts = new UniversalEncryptOptions
        {
            InputFiles = [.. _files],
            OutputExePath = outputPath,
            EncryptionKey = EncryptionKeyBox.Text.Trim(),
            ProductId = ProductIdBox.Text.Trim(),
            BackupOriginalAsBak = BackupBakCheck.IsChecked == true,
            Mode = GetSelectedMode(),
            BindingFlags = GetSelectedBindingFlags(),
            CustomIconPath = IconPathBox.Text.Trim(),
            DialogTitle = DialogTitleBox.Text.Trim(),
            DialogHint = DialogHintBox.Text.Trim()
        };

        _isConverting = true;
        ConvertAndEncryptBtn.IsEnabled = false;
        ActionBarStateChanged?.Invoke(this, EventArgs.Empty);
        try
        {
            var progWin = new ArchiveProgressWindow(_settings, Path.GetFileName(outputPath));
            progWin.Activate();
            var result = await progWin.RunOperationAsync(
                (progress, pause, ct) => Task.Run(() => UniversalEncryptorService.CreateEncryptedExe(opts, null, progress, pause, ct), ct),
                autoCloseOnSuccess: true);

            if (result.Success)
            {
                _lastCreatedExePath = result.OutputPath;
                UpdateFooterForActiveTab();
            }
            ShowConvertStatus(result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, result.Message);
        }
        finally
        {
            _isConverting = false;
            ConvertAndEncryptBtn.IsEnabled = true;
            ActionBarStateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnLaunchCreatedExeClick(object sender, RoutedEventArgs e) => LaunchCreatedExe();

    public void LaunchCreatedExe()
    {
        if (!string.IsNullOrWhiteSpace(_lastCreatedExePath) && File.Exists(_lastCreatedExePath))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_lastCreatedExePath)
            {
                UseShellExecute = true
            });
        }
    }

    private void OnUseThisPcIdClick(object sender, RoutedEventArgs e)
    {
        KeygenMachineIdBox.Text = HardwareIdService.GetMachineId(GetSelectedBindingFlags());
    }

    private void OnLimitCheckChanged(object sender, RoutedEventArgs e)
    {
        if (LimitOptionsGrid != null)
            LimitOptionsGrid.Visibility = EnableLimitCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnGenerateOpenPasswordClick(object sender, RoutedEventArgs e) => GenerateOpenPassword();

    public void GenerateOpenPassword()
    {
        try
        {
            bool hasLimit = EnableLimitCheck.IsChecked == true;
            DateTime? expiryUtc = hasLimit && ExpiryDatePicker.Date.HasValue
                ? DateTime.SpecifyKind(ExpiryDatePicker.Date.Value.Date.AddDays(1).AddSeconds(-1), DateTimeKind.Utc)
                : null;

            var opts = new OpenPasswordOptions
            {
                EncryptionKey = KeygenEncryptionKeyBox.Text.Trim(),
                MachineId = KeygenMachineIdBox.Text.Trim(),
                EnableExpiryOrLimit = hasLimit,
                MaxOpenCount = hasLimit && !double.IsNaN(MaxOpensBox.Value)
                    ? (ushort)Math.Clamp(MaxOpensBox.Value, 0, ushort.MaxValue)
                    : (ushort)0,
                ExpiryUtc = expiryUtc
            };

            string openPw = UnlockPasswordService.GenerateOpenPassword(opts);
            GeneratedPasswordBox.Text = openPw;
            ShowKeygenStatus(InfoBarSeverity.Success, LocalizationService.Get("MsgOpenPwGenerated", _settings.Language));
        }
        catch (Exception ex)
        {
            ShowKeygenStatus(InfoBarSeverity.Error, ex.Message);
        }
    }

    private void OnCopyGeneratedPasswordClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(GeneratedPasswordBox.Text)) return;
        var dp = new DataPackage();
        dp.SetText(GeneratedPasswordBox.Text);
        Clipboard.SetContent(dp);
        ShowKeygenStatus(InfoBarSeverity.Informational, LocalizationService.Get("MsgOpenPwCopied", _settings.Language));
    }

    private void ShowConvertStatus(InfoBarSeverity severity, string message)
    {
        ConvertStatusBar.Severity = severity;
        ConvertStatusBar.Message = message;
        ConvertStatusBar.IsOpen = true;

        _convertToastCts?.Cancel();
        _convertToastCts?.Dispose();
        var cts = new CancellationTokenSource();
        _convertToastCts = cts;
        _ = AutoHideBarAsync(ConvertStatusBar, cts.Token);
    }

    private void ShowKeygenStatus(InfoBarSeverity severity, string message)
    {
        KeygenStatusBar.Severity = severity;
        KeygenStatusBar.Message = message;
        KeygenStatusBar.IsOpen = true;

        _keygenToastCts?.Cancel();
        _keygenToastCts?.Dispose();
        var cts = new CancellationTokenSource();
        _keygenToastCts = cts;
        _ = AutoHideBarAsync(KeygenStatusBar, cts.Token);
    }

    private static async Task AutoHideBarAsync(InfoBar bar, CancellationToken ct)
    {
        try
        {
            await Task.Delay(5000, ct);
            bar.IsOpen = false;
        }
        catch (TaskCanceledException) { }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);
}
