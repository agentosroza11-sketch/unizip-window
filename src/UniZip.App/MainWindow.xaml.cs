using System.Collections.ObjectModel;
using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using UniZip.App.Dialogs;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace UniZip.App;

public sealed partial class MainWindow : Window
{
    private readonly UniZipSettings _settings;
    private readonly UISettings _uiSettings = new();
    private readonly ObservableCollection<FileSystemItem> _visibleItems = [];
    private List<FileSystemItem> _allItems = [];
    private ArchiveService _archiveService;

    private string? _currentDirectory;
    private string? _currentArchivePath;
    private string? _currentArchivePassword;
    private List<string> _clipboardPaths = [];
    private bool _clipboardIsCut;
    private CancellationTokenSource? _toastCts;

    public MainWindow(IReadOnlyList<string>? initialPaths = null, string? startupAction = null)
    {
        InitializeComponent();
        _settings = App.Settings;
        _archiveService = new ArchiveService(_settings.Custom7zPath);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragRegion);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1200, 760));

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "UniZip.ico");
        if (File.Exists(iconPath))
            AppWindow.SetIcon(iconPath);

        FileBrowserList.ItemsSource = _visibleItems;
        _uiSettings.ColorValuesChanged += (_, _) => DispatcherQueue.TryEnqueue(ApplyTheme);

        ApplyTheme();
        ApplyLocalization();
        UpdateEngineStatus();

        ShortcutHintsBar.Visibility = _settings.ShowShortcutHintsBar ? Visibility.Visible : Visibility.Collapsed;

        string? firstPath = initialPaths?.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(firstPath) && Directory.Exists(firstPath))
            NavigateToDirectory(firstPath);
        else if (!string.IsNullOrWhiteSpace(firstPath) && File.Exists(firstPath) && ArchiveService.IsArchiveFile(firstPath) && (startupAction == null || startupAction == "open"))
        {
            NavigateToDirectory(Path.GetDirectoryName(firstPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop));
            WindowRootGrid.Loaded += async (_, _) => await OpenArchiveAsync(firstPath);
        }
        else if (!string.IsNullOrWhiteSpace(firstPath) && File.Exists(firstPath))
            NavigateToDirectory(Path.GetDirectoryName(firstPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop));
        else
            NavigateToComputerRoot();

        if (initialPaths != null && initialPaths.Count > 0 && !string.IsNullOrWhiteSpace(startupAction) && startupAction != "open")
        {
            var capturedPaths = initialPaths.ToList();
            WindowRootGrid.Loaded += async (_, _) => await ExecuteStartupActionAsync(capturedPaths, startupAction);
        }
    }

    private async Task ExecuteStartupActionAsync(List<string> targetPaths, string action)
    {
        if (targetPaths.Count == 0) return;
        string targetPath = targetPaths[0];
        switch (action)
        {
            case "compress":
                await OpenCompressDialogWithPathsAsync(targetPaths, null);
                break;
            case "compress-uzp":
                await OpenCompressDialogWithPathsAsync(targetPaths, ArchiveFormat.Uzp);
                break;
            case "encrypt-exe":
                await OpenEncryptorWithPathsAsync(targetPaths, openPasswordTabFirst: false);
                break;
            case "quick-7z":
            case "quick-zip":
            {
                bool isZip = action == "quick-zip";
                string dir = Path.GetDirectoryName(targetPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string baseName = targetPaths.Count == 1
                    ? (Directory.Exists(targetPath)
                        ? Path.GetFileName(targetPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                        : Path.GetFileNameWithoutExtension(targetPath))
                    : Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (string.IsNullOrWhiteSpace(baseName)) baseName = "Archive";
                string outArc = Path.Combine(dir, baseName + (isZip ? ".zip" : ".7z"));
                var opts = new CompressOptions
                {
                    InputPaths = targetPaths,
                    OutputPath = outArc,
                    Format = isZip ? ArchiveFormat.Zip : ArchiveFormat.SevenZip,
                    Level = _settings.DefaultCompressionLevel
                };
                var res = await RunCreateArchiveWithProgressAsync(opts);
                ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
                OnRefreshClick(this, new RoutedEventArgs());
                break;
            }
            case "extract":
                await ExtractSpecificArchiveAsync(targetPath, null);
                break;
            case "extract-here":
            {
                string dir = Path.GetDirectoryName(targetPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                await ExtractSpecificArchiveAsync(targetPath, dir);
                break;
            }
            case "extract-smart":
            {
                string dir = Path.GetDirectoryName(targetPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string? pw = null;
                if (targetPath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase))
                {
                    pw = await PromptPasswordAsync($"Decrypt {Path.GetFileName(targetPath)}");
                    if (pw == null) return;
                }
                var res = await _archiveService.ExtractSmartAsync(targetPath, dir, pw, propagateMotw: true);
                ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
                OnRefreshClick(this, new RoutedEventArgs());
                break;
            }
            case "hash":
                if (File.Exists(targetPath))
                    await ShowHashDialogAsync(targetPath);
                break;
            case "extract-folder":
            {
                string dir = Path.GetDirectoryName(targetPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string folderName = Path.GetFileNameWithoutExtension(targetPath);
                await ExtractSpecificArchiveAsync(targetPath, Path.Combine(dir, folderName));
                break;
            }
            case "test":
            {
                string? pw = null;
                if (targetPath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase))
                {
                    pw = await PromptPasswordAsync($"Test {Path.GetFileName(targetPath)}");
                    if (pw == null) return;
                }
                var res = await _archiveService.TestArchiveAsync(targetPath, pw);
                ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
                break;
            }
        }
    }

    private async Task ExtractSpecificArchiveAsync(string archivePath, string? destinationDir)
    {
        if (string.IsNullOrEmpty(destinationDir))
        {
            var folderPicker = new FolderPicker();
            folderPicker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(folderPicker, GetHwnd());
            var folder = await folderPicker.PickSingleFolderAsync();
            if (folder == null) return;
            destinationDir = folder.Path;
        }

        string? pw = _currentArchivePassword;
        if (archivePath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(pw))
        {
            pw = await PromptPasswordAsync($"Decrypt {Path.GetFileName(archivePath)}");
            if (pw == null) return;
        }

        var res = await _archiveService.ExtractArchiveAsync(archivePath, destinationDir, pw);
        ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
        OnRefreshClick(this, new RoutedEventArgs());
    }

    private nint GetHwnd() => WindowNative.GetWindowHandle(this);

    private void ApplyTheme()
    {
        ElementTheme theme = _settings.ThemeMode switch
        {
            AppThemeMode.Dark => ElementTheme.Dark,
            AppThemeMode.Light => ElementTheme.Light,
            _ => ElementTheme.Default
        };

        WindowRootGrid.RequestedTheme = theme;
        ShortcutHintsBar.RequestedTheme = theme;
        if (ItemContextMenu != null)
            ItemContextMenu.OverlayInputPassThroughElement = FileBrowserList;

        string primary = string.IsNullOrWhiteSpace(_settings.PrimaryFont) ? "AgentosUI" : _settings.PrimaryFont;
        string fallback = string.IsNullOrWhiteSpace(_settings.KhmerFallbackFont) ? "Leelawadee UI" : _settings.KhmerFallbackFont;
        FileBrowserList.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily($"{primary}, {fallback}, Leelawadee UI, Segoe UI");
        FileBrowserList.FontSize = _settings.FontSize <= 0 ? 10 : _settings.FontSize;

        bool isDark = theme == ElementTheme.Dark ||
                      (theme == ElementTheme.Default && IsSystemDark());

        ThemeToggleIcon.Glyph = isDark ? "\uE706" : "\uE708";

        var titleBar = AppWindow.TitleBar;
        if (titleBar != null)
        {
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
            titleBar.ButtonForegroundColor = isDark ? Colors.White : Colors.Black;
            titleBar.ButtonHoverForegroundColor = isDark ? Colors.White : Colors.Black;
            titleBar.ButtonHoverBackgroundColor = isDark
                ? Color.FromArgb(24, 255, 255, 255)
                : Color.FromArgb(20, 0, 0, 0);
        }
    }

    private bool IsSystemDark()
    {
        Color bg = _uiSettings.GetColorValue(UIColorType.Background);
        return (bg.R + bg.G + bg.B) < 384;
    }

    private void ApplyLocalization()
    {
        AppLanguage lang = _settings.Language;
        Title = "UniZip";
        TitleBarAppText.Text = LocalizationService.Get("AppTitle", lang);
        LangToggleText.Text = LocalizationService.Get("LangToggle", lang);
        AddBarBtn.Label = LocalizationService.Get("Add", lang);
        ExtractBarBtn.Label = LocalizationService.Get("Extract", lang);
        TestBarBtn.Label = LocalizationService.Get("Test", lang);
        CopyBarBtn.Label = LocalizationService.Get("Copy", lang);
        CutBarBtn.Label = LocalizationService.Get("Cut", lang);
        DeleteBarBtn.Label = LocalizationService.Get("Delete", lang);
        InfoBarBtn.Label = LocalizationService.Get("Info", lang);
        EncryptExeBarBtn.Label = LocalizationService.Get("EncryptExe", lang);
        OpenPasswordBarBtn.Label = LocalizationService.Get("OpenPassword", lang);
        CompressUzpBarBtn.Label = LocalizationService.Get("UzpArchive", lang);
        OpenItemBarBtn.Label = LocalizationService.Get("Open", lang);
        HashBarBtn.Label = LocalizationService.Get("CtxHash", lang);
        SplitCombineBarBtn.Label = LocalizationService.Get("CtxSplit", lang);
        BenchmarkBarBtn.Label = LocalizationService.Get("CtxBenchmark", lang);
        NewFolderBarBtn.Label = LocalizationService.Get("CtxNewFolder", lang);
        RenameBarBtn.Label = LocalizationService.Get("CtxRename", lang);
        SettingsBarBtn.Label = LocalizationService.Get("Settings", lang);
        ShortcutsBarBtn.Label = LocalizationService.Get("Help", lang);
        SearchBox.PlaceholderText = LocalizationService.Get("SearchPlaceholder", lang);
        NameColHeader.Text = LocalizationService.Get("ColName", lang);
        SizeColHeader.Text = LocalizationService.Get("ColSize", lang);
        PackedColHeader.Text = LocalizationService.Get("ColPacked", lang);
        ModifiedColHeader.Text = LocalizationService.Get("ColModified", lang);
        TypeColHeader.Text = LocalizationService.Get("ColType", lang);
        HintsBarText.Text = LocalizationService.Get("HintsBarText", lang);

        // Context Menu
        CtxOpenItem.Text = LocalizationService.Get("CtxOpen", lang);
        CtxAddArchiveItem.Text = LocalizationService.Get("CtxAddArchive", lang);
        CtxCompressUzpItem.Text = LocalizationService.Get("CtxCompressUzp", lang);
        CtxEncryptExeItem.Text = LocalizationService.Get("CtxEncryptExe", lang);
        CtxExtractItem.Text = LocalizationService.Get("CtxExtract", lang);
        CtxExtractSmartItem.Text = LocalizationService.Get("CtxExtractSmart", lang);
        CtxTestItem.Text = LocalizationService.Get("CtxTest", lang);
        CtxHashItem.Text = LocalizationService.Get("CtxHash", lang);
        CtxSplitItem.Text = LocalizationService.Get("CtxSplit", lang);
        CtxRenameItem.Text = LocalizationService.Get("CtxRename", lang);
        CtxCopyItem.Text = LocalizationService.Get("Copy", lang);
        CtxCutItem.Text = LocalizationService.Get("Cut", lang);
        CtxDeleteItem.Text = LocalizationService.Get("Delete", lang);
        CtxPropertiesItem.Text = LocalizationService.Get("CtxProperties", lang);

        if (string.IsNullOrEmpty(_currentDirectory) && string.IsNullOrEmpty(_currentArchivePath))
            AddressBox.Text = LocalizationService.Get("Computer", lang);

        UpdateEngineStatus();
        UpdateSelectionStatus();
    }

    private void UpdateEngineStatus()
    {
        _archiveService = new ArchiveService(_settings.Custom7zPath);
        string? sz = _archiveService.FindSevenZipExecutable();
        EngineStatusText.Text = sz != null
            ? LocalizationService.Get("EngineReady7z", _settings.Language)
            : LocalizationService.Get("EngineReadyManaged", _settings.Language);
    }

    private void NavigateToComputerRoot()
    {
        _currentDirectory = null;
        _currentArchivePath = null;
        _currentArchivePassword = null;
        AddressBox.Text = LocalizationService.Get("Computer", _settings.Language);

        var list = new List<FileSystemItem>();

        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
        {
            list.Add(new FileSystemItem
            {
                Name = $"{drive.Name.TrimEnd('\\')} ({drive.VolumeLabel})",
                FullPath = drive.RootDirectory.FullName,
                IsDirectory = true,
                IsDrive = true,
                Size = drive.TotalSize,
                TypeDescription = drive.DriveType.ToString(),
                IconGlyph = "\uEDA2"
            });
        }

        AddQuickFolder(list, "Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "\uE8A5");
        AddQuickFolder(list, "Desktop", Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "\uE7F4");
        AddQuickFolder(list, "Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), "\uE896");

        SetItems(list);
    }

    private static void AddQuickFolder(List<FileSystemItem> list, string label, string path, string glyph)
    {
        if (Directory.Exists(path))
        {
            list.Add(new FileSystemItem
            {
                Name = label,
                FullPath = path,
                IsDirectory = true,
                TypeDescription = "System Folder",
                IconGlyph = glyph
            });
        }
    }

    private void NavigateToDirectory(string dirPath)
    {
        if (!Directory.Exists(dirPath))
        {
            ShowBanner(InfoBarSeverity.Warning, $"Folder not found: {dirPath}");
            return;
        }

        _currentDirectory = dirPath;
        _currentArchivePath = null;
        _currentArchivePassword = null;
        AddressBox.Text = dirPath;

        var list = new List<FileSystemItem>();
        try
        {
            foreach (string sub in Directory.EnumerateDirectories(dirPath).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var di = new DirectoryInfo(sub);
                list.Add(new FileSystemItem
                {
                    Name = di.Name,
                    FullPath = di.FullName,
                    IsDirectory = true,
                    Modified = di.LastWriteTime,
                    TypeDescription = "Folder",
                    IconGlyph = "\uE8B7"
                });
            }

            foreach (string file in Directory.EnumerateFiles(dirPath).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var fi = new FileInfo(file);
                bool isArc = ArchiveService.IsArchiveFile(fi.FullName);
                bool isUzp = fi.Extension.Equals(".uzp", StringComparison.OrdinalIgnoreCase);
                list.Add(new FileSystemItem
                {
                    Name = fi.Name,
                    FullPath = fi.FullName,
                    IsArchive = isArc,
                    IsEncrypted = isUzp,
                    Size = fi.Length,
                    Modified = fi.LastWriteTime,
                    TypeDescription = isUzp ? "UZP Encrypted Archive" : isArc ? $"{fi.Extension.TrimStart('.').ToUpperInvariant()} Archive" : $"{fi.Extension.TrimStart('.').ToUpperInvariant()} File",
                    IconGlyph = isUzp ? "\uE72E" : isArc ? "\uE7B8" : "\uE8A5"
                });
            }
        }
        catch (Exception ex)
        {
            ShowBanner(InfoBarSeverity.Error, ex.Message);
        }

        SetItems(list);
    }

    private async Task OpenArchiveAsync(string archivePath)
    {
        string? password = null;
        if (archivePath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase))
        {
            password = await PromptPasswordAsync($"Unlock {Path.GetFileName(archivePath)}");
            if (password == null) return;
        }

        try
        {
            var entries = await Task.Run(() => _archiveService.ListArchiveEntries(archivePath, password));
            _currentArchivePath = archivePath;
            _currentArchivePassword = password;
            _currentDirectory = Path.GetDirectoryName(archivePath);
            AddressBox.Text = archivePath;
            SetItems(entries);
        }
        catch (Exception ex)
        {
            ShowBanner(InfoBarSeverity.Error, $"Failed to open archive: {ex.Message}");
        }
    }

    private void SetItems(List<FileSystemItem> items)
    {
        _allItems = items;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        string q = SearchBox?.Text?.Trim() ?? string.Empty;
        _visibleItems.Clear();
        foreach (var item in _allItems)
        {
            if (string.IsNullOrEmpty(q) || item.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                _visibleItems.Add(item);
        }
        UpdateSelectionStatus();
    }

    private void UpdateSelectionStatus()
    {
        SelectionStatusText.Text = LocalizationService.FormatSelected(
            FileBrowserList.SelectedItems.Count,
            _visibleItems.Count,
            _settings.Language);
    }

    private List<FileSystemItem> GetSelectedItems() =>
        FileBrowserList.SelectedItems.OfType<FileSystemItem>().ToList();

    private void ShowBanner(InfoBarSeverity severity, string message)
    {
        MainInfoBar.Severity = severity;
        MainInfoBar.Message = message;
        MainInfoBar.IsOpen = true;

        _toastCts?.Cancel();
        _toastCts?.Dispose();
        var cts = new CancellationTokenSource();
        _toastCts = cts;

        _ = AutoHideInfoBarAsync(MainInfoBar, cts.Token);
    }

    private static async Task AutoHideInfoBarAsync(InfoBar bar, CancellationToken ct)
    {
        try
        {
            await Task.Delay(5000, ct);
            bar.IsOpen = false;
        }
        catch (TaskCanceledException) { }
    }

    private async Task<string?> PromptPasswordAsync(string title)
    {
        var pwBox = new PasswordBox { PlaceholderText = LocalizationService.Get("PasswordPlaceholder", _settings.Language) };
        var dlg = new ContentDialog
        {
            Title = title,
            Content = pwBox,
            PrimaryButtonText = LocalizationService.Get("UnlockBtn", _settings.Language),
            CloseButtonText = LocalizationService.Get("Cancel", _settings.Language),
            DefaultButton = ContentDialogButton.Primary,
            CornerRadius = new CornerRadius(16),
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };
        return await dlg.ShowAsync() == ContentDialogResult.Primary ? pwBox.Password : null;
    }

    // --- Event Handlers ---

    private async void OnFileListDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (FileBrowserList.SelectedItem is not FileSystemItem item) return;
        await OpenItemAsync(item);
    }

    private async void OnOpenSelectedClick(object sender, RoutedEventArgs e)
    {
        if (FileBrowserList.SelectedItem is FileSystemItem item)
            await OpenItemAsync(item);
    }

    private async Task OpenItemAsync(FileSystemItem item)
    {
        if (item.IsArchiveEntry)
        {
            ShowBanner(InfoBarSeverity.Informational, "Use Extract to unpack files from this archive.");
            return;
        }

        if (item.IsDirectory)
        {
            NavigateToDirectory(item.FullPath);
            return;
        }

        if (item.IsArchive)
        {
            await OpenArchiveAsync(item.FullPath);
            return;
        }

        if (File.Exists(item.FullPath))
        {
            try
            {
                Process.Start(new ProcessStartInfo(item.FullPath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowBanner(InfoBarSeverity.Error, ex.Message);
            }
        }
    }

    private void OnFileListSelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateSelectionStatus();

    private void OnFileListDragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
            e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
    }

    private async void OnFileListDrop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
            return;

        var items = await e.DataView.GetStorageItemsAsync();
        var paths = items.Select(i => i.Path).Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        if (paths.Count == 0) return;

        if (paths.Count == 1 && File.Exists(paths[0]) && ArchiveService.IsArchiveFile(paths[0]))
        {
            await OpenArchiveAsync(paths[0]);
            return;
        }

        await OpenCompressDialogWithPathsAsync(paths, null);
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void OnUpClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_currentArchivePath))
        {
            string? dir = Path.GetDirectoryName(_currentArchivePath);
            if (!string.IsNullOrEmpty(dir)) NavigateToDirectory(dir);
            else NavigateToComputerRoot();
            return;
        }

        if (string.IsNullOrEmpty(_currentDirectory))
            return;

        DirectoryInfo? parent = Directory.GetParent(_currentDirectory);
        if (parent != null) NavigateToDirectory(parent.FullName);
        else NavigateToComputerRoot();
    }

    private void OnComputerClick(object sender, RoutedEventArgs e) => NavigateToComputerRoot();

    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_currentArchivePath))
            _ = OpenArchiveAsync(_currentArchivePath);
        else if (!string.IsNullOrEmpty(_currentDirectory))
            NavigateToDirectory(_currentDirectory);
        else
            NavigateToComputerRoot();
    }

    private void OnAddressBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        string target = AddressBox.Text.Trim();
        if (Directory.Exists(target))
            NavigateToDirectory(target);
        else if (File.Exists(target) && ArchiveService.IsArchiveFile(target))
            _ = OpenArchiveAsync(target);
        else
            NavigateToComputerRoot();
    }

    private async void OnAddClick(object sender, RoutedEventArgs e) => await OpenCompressDialogAsync(null);

    private async void OnCompressUzpClick(object sender, RoutedEventArgs e) => await OpenCompressDialogAsync(ArchiveFormat.Uzp);

    private async Task OpenCompressDialogAsync(ArchiveFormat? overrideFormat)
    {
        var paths = GetSelectedItems().Where(i => !i.IsArchiveEntry && !i.IsDrive).Select(i => i.FullPath).ToList();
        await OpenCompressDialogWithPathsAsync(paths, overrideFormat);
    }

    private async Task OpenCompressDialogWithPathsAsync(List<string> paths, ArchiveFormat? overrideFormat)
    {
        var dlg = new CompressDialog(GetHwnd(), paths, _settings, overrideFormat)
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };

        var dlgResult = await dlg.ShowAsync();
        if (dlg.SwitchToEncryptExe)
        {
            await OpenEncryptorWithPathsAsync(dlg.SelectedInputPaths, openPasswordTabFirst: false);
            return;
        }

        if (dlgResult == ContentDialogResult.Primary && dlg.ResultOptions != null)
        {
            var res = await RunCreateArchiveWithProgressAsync(dlg.ResultOptions);
            ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
            OnRefreshClick(this, new RoutedEventArgs());
        }
    }

    private async Task<ArchiveOperationResult> RunCreateArchiveWithProgressAsync(CompressOptions options)
    {
        var progWin = new ArchiveProgressWindow(_settings, Path.GetFileName(options.OutputPath));
        progWin.Activate();
        return await progWin.RunOperationAsync(
            (progress, pause, ct) => _archiveService.CreateArchiveAsync(options, progress, pause, ct),
            autoCloseOnSuccess: true);
    }

    private async void OnExtractClick(object sender, RoutedEventArgs e)
    {
        string? archivePath = _currentArchivePath ?? GetSelectedItems().FirstOrDefault(i => i.IsArchive)?.FullPath;
        if (string.IsNullOrEmpty(archivePath))
        {
            ShowBanner(InfoBarSeverity.Warning, "Select an archive (.7z, .zip, .rar, .tar, .uzp) to extract.");
            return;
        }

        var folderPicker = new FolderPicker();
        folderPicker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(folderPicker, GetHwnd());
        var folder = await folderPicker.PickSingleFolderAsync();
        if (folder == null) return;

        string? pw = _currentArchivePassword;
        if (archivePath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(pw))
        {
            pw = await PromptPasswordAsync($"Decrypt {Path.GetFileName(archivePath)}");
            if (pw == null) return;
        }

        var res = await _archiveService.ExtractArchiveAsync(archivePath, folder.Path, pw);
        ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
    }

    private async void OnTestClick(object sender, RoutedEventArgs e)
    {
        string? archivePath = _currentArchivePath ?? GetSelectedItems().FirstOrDefault(i => i.IsArchive)?.FullPath;
        if (string.IsNullOrEmpty(archivePath))
        {
            ShowBanner(InfoBarSeverity.Warning, "Select an archive to test.");
            return;
        }

        string? pw = _currentArchivePassword;
        if (archivePath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(pw))
        {
            pw = await PromptPasswordAsync($"Test {Path.GetFileName(archivePath)}");
            if (pw == null) return;
        }

        var res = await _archiveService.TestArchiveAsync(archivePath, pw);
        ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        _clipboardPaths = GetSelectedItems().Where(i => !i.IsArchiveEntry && !i.IsDrive).Select(i => i.FullPath).ToList();
        _clipboardIsCut = false;
        if (_clipboardPaths.Count > 0)
            ShowBanner(InfoBarSeverity.Informational, $"Copied {_clipboardPaths.Count} item(s).");
    }

    private void OnCutClick(object sender, RoutedEventArgs e)
    {
        _clipboardPaths = GetSelectedItems().Where(i => !i.IsArchiveEntry && !i.IsDrive).Select(i => i.FullPath).ToList();
        _clipboardIsCut = true;
        if (_clipboardPaths.Count > 0)
            ShowBanner(InfoBarSeverity.Informational, $"Cut {_clipboardPaths.Count} item(s). Press Ctrl+V in target folder to paste.");
    }

    private void PasteClipboardItems()
    {
        if (_clipboardPaths.Count == 0 || string.IsNullOrEmpty(_currentDirectory) || !string.IsNullOrEmpty(_currentArchivePath))
            return;

        int movedOrCopied = 0;
        foreach (string src in _clipboardPaths)
        {
            try
            {
                string dest = Path.Combine(_currentDirectory, Path.GetFileName(src));
                if (File.Exists(src))
                {
                    if (_clipboardIsCut) File.Move(src, dest, overwrite: true);
                    else File.Copy(src, dest, overwrite: true);
                    movedOrCopied++;
                }
                else if (Directory.Exists(src) && !string.Equals(src, dest, StringComparison.OrdinalIgnoreCase))
                {
                    if (_clipboardIsCut) Directory.Move(src, dest);
                    else CopyDirectoryRecursive(src, dest);
                    movedOrCopied++;
                }
            }
            catch (Exception ex)
            {
                ShowBanner(InfoBarSeverity.Error, ex.Message);
            }
        }
        if (_clipboardIsCut) _clipboardPaths.Clear();
        ShowBanner(InfoBarSeverity.Success, $"Pasted {movedOrCopied} item(s).");
        OnRefreshClick(this, new RoutedEventArgs());
    }

    private static void CopyDirectoryRecursive(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (string file in Directory.EnumerateFiles(sourceDir))
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
        foreach (string sub in Directory.EnumerateDirectories(sourceDir))
            CopyDirectoryRecursive(sub, Path.Combine(destDir, Path.GetFileName(sub)));
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        var targets = GetSelectedItems().Where(i => !i.IsArchiveEntry && !i.IsDrive).ToList();
        if (targets.Count == 0) return;

        var confirm = new ContentDialog
        {
            Title = LocalizationService.Get("ConfirmDeleteTitle", _settings.Language),
            Content = _settings.Language == AppLanguage.Khmer
                ? $"តើអ្នកប្រាកដជាចង់លុប {targets.Count} ធាតុជាអចិន្ត្រៃយ៍មែនទេ?"
                : $"Permanently delete {targets.Count} item(s)?",
            PrimaryButtonText = LocalizationService.Get("Delete", _settings.Language),
            CloseButtonText = LocalizationService.Get("Cancel", _settings.Language),
            CornerRadius = new CornerRadius(16),
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };

        if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;

        foreach (var t in targets)
        {
            try
            {
                if (t.IsDirectory && Directory.Exists(t.FullPath)) Directory.Delete(t.FullPath, true);
                else if (File.Exists(t.FullPath)) File.Delete(t.FullPath);
            }
            catch (Exception ex)
            {
                ShowBanner(InfoBarSeverity.Error, ex.Message);
            }
        }
        OnRefreshClick(this, new RoutedEventArgs());
    }

    private async void OnInfoClick(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedItems().FirstOrDefault();
        if (item == null) return;
        string details = $"Name: {item.Name}\nPath: {item.FullPath}\nType: {item.TypeDescription}\nSize: {item.SizeDisplay}\nModified: {item.ModifiedDisplay}";
        var dlg = new ContentDialog
        {
            Title = LocalizationService.Get("CtxProperties", _settings.Language),
            Content = new TextBlock { Text = details, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = LocalizationService.Get("CloseModal", _settings.Language),
            CornerRadius = new CornerRadius(16),
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };
        await dlg.ShowAsync();
    }

    private async void OnEncryptExeClick(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedItems().Where(i => !i.IsArchiveEntry && !i.IsDrive).Select(i => i.FullPath).ToList();
        await OpenEncryptorWithPathsAsync(selected, openPasswordTabFirst: false);
    }

    private async Task OpenEncryptorWithPathsAsync(List<string> selected, bool openPasswordTabFirst)
    {
        try
        {
            var dlg = new EncryptorDialog(GetHwnd(), _settings, selected, openPasswordTabFirst: openPasswordTabFirst)
            {
                XamlRoot = Content.XamlRoot,
                RequestedTheme = WindowRootGrid.RequestedTheme
            };
            await dlg.ShowAsync();
            OnRefreshClick(this, new RoutedEventArgs());
        }
        catch (Exception ex)
        {
            ShowBanner(InfoBarSeverity.Error, $"Encryptor dialog error: {ex.Message}");
        }
    }

    private async void OnOpenPasswordClick(object sender, RoutedEventArgs e)
    {
        await OpenEncryptorWithPathsAsync([], openPasswordTabFirst: true);
    }

    private async void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var dlg = new SettingsDialog(_settings)
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };
        await dlg.ShowAsync();
        if (dlg.Applied)
        {
            ApplyTheme();
            ApplyLocalization();
            UpdateEngineStatus();
            ShortcutHintsBar.Visibility = _settings.ShowShortcutHintsBar ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private async void OnShortcutsClick(object sender, RoutedEventArgs e)
    {
        var dlg = new ShortcutsDialog(_settings.Language)
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };
        await dlg.ShowAsync();
    }

    private async Task ShowHashDialogAsync(string filePath)
    {
        var dlg = new HashDialog(filePath, _settings.Language)
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };
        await dlg.ShowAsync();
    }

    private async void OnHashClick(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedItems().FirstOrDefault(i => !i.IsDirectory && !i.IsArchiveEntry && File.Exists(i.FullPath));
        if (item == null)
        {
            ShowBanner(InfoBarSeverity.Warning, "Select a file to compute CRC-32 / CRC-64 / MD5 / SHA-1 / SHA-256.");
            return;
        }
        await ShowHashDialogAsync(item.FullPath);
    }

    private async void OnSplitCombineClick(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedItems().FirstOrDefault(i => !i.IsDirectory && !i.IsArchiveEntry && File.Exists(i.FullPath));
        var dlg = new SplitCombineDialog(item?.FullPath, _settings.Language)
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };
        await dlg.ShowAsync();
        OnRefreshClick(this, new RoutedEventArgs());
    }

    private async void OnBenchmarkClick(object sender, RoutedEventArgs e)
    {
        var dlg = new BenchmarkDialog(_settings.Language)
        {
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };
        await dlg.ShowAsync();
    }

    private async void OnExtractSmartClick(object sender, RoutedEventArgs e)
    {
        string? archivePath = _currentArchivePath ?? GetSelectedItems().FirstOrDefault(i => i.IsArchive)?.FullPath;
        if (string.IsNullOrEmpty(archivePath))
        {
            ShowBanner(InfoBarSeverity.Warning, "Select an archive to smart-extract.");
            return;
        }
        string dir = Path.GetDirectoryName(archivePath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        string? pw = _currentArchivePassword;
        if (archivePath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(pw))
        {
            pw = await PromptPasswordAsync($"Decrypt {Path.GetFileName(archivePath)}");
            if (pw == null) return;
        }
        var res = await _archiveService.ExtractSmartAsync(archivePath, dir, pw, propagateMotw: true);
        ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
        OnRefreshClick(this, new RoutedEventArgs());
    }

    private async void OnNewFolderClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_currentDirectory) || !string.IsNullOrEmpty(_currentArchivePath)) return;
        var box = new TextBox { PlaceholderText = "New folder name..." };
        var dlg = new ContentDialog
        {
            Title = _settings.Language == AppLanguage.Khmer ? "បង្កើតថតថ្មី" : "New Folder",
            Content = box,
            PrimaryButtonText = LocalizationService.Get("Apply", _settings.Language),
            CloseButtonText = LocalizationService.Get("Cancel", _settings.Language),
            DefaultButton = ContentDialogButton.Primary,
            CornerRadius = new CornerRadius(16),
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };
        if (await dlg.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(box.Text))
        {
            try
            {
                Directory.CreateDirectory(Path.Combine(_currentDirectory, box.Text.Trim()));
                OnRefreshClick(this, new RoutedEventArgs());
            }
            catch (Exception ex) { ShowBanner(InfoBarSeverity.Error, ex.Message); }
        }
    }

    private async void OnRenameClick(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedItems().FirstOrDefault(i => !i.IsArchiveEntry && !i.IsDrive);
        if (item == null) return;
        var box = new TextBox { Text = item.Name };
        var dlg = new ContentDialog
        {
            Title = _settings.Language == AppLanguage.Khmer ? "ប្តូរឈ្មោះ" : "Rename",
            Content = box,
            PrimaryButtonText = LocalizationService.Get("Apply", _settings.Language),
            CloseButtonText = LocalizationService.Get("Cancel", _settings.Language),
            DefaultButton = ContentDialogButton.Primary,
            CornerRadius = new CornerRadius(16),
            XamlRoot = Content.XamlRoot,
            RequestedTheme = WindowRootGrid.RequestedTheme
        };
        if (await dlg.ShowAsync() == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(box.Text))
        {
            try
            {
                string parent = Path.GetDirectoryName(item.FullPath) ?? string.Empty;
                string newPath = Path.Combine(parent, box.Text.Trim());
                if (item.IsDirectory) Directory.Move(item.FullPath, newPath);
                else File.Move(item.FullPath, newPath);
                OnRefreshClick(this, new RoutedEventArgs());
            }
            catch (Exception ex) { ShowBanner(InfoBarSeverity.Error, ex.Message); }
        }
    }

    private void OnLangToggleClick(object sender, RoutedEventArgs e)
    {
        _settings.Language = _settings.Language == AppLanguage.Khmer ? AppLanguage.English : AppLanguage.Khmer;
        _settings.Save();
        ApplyLocalization();
    }

    private void OnThemeToggleClick(object sender, RoutedEventArgs e)
    {
        _settings.ThemeMode = _settings.ThemeMode switch
        {
            AppThemeMode.System => AppThemeMode.Dark,
            AppThemeMode.Dark => AppThemeMode.Light,
            _ => AppThemeMode.System
        };
        _settings.Save();
        ApplyTheme();
    }

    private void OnHideHintsBarClick(object sender, RoutedEventArgs e)
    {
        ShortcutHintsBar.Visibility = Visibility.Collapsed;
        _settings.ShowShortcutHintsBar = false;
        _settings.Save();
    }

    private void OnWindowKeyDown(object sender, KeyRoutedEventArgs e)
    {
        bool ctrl = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        bool shift = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        bool alt = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (ctrl && shift && e.Key == VirtualKey.H)
        {
            bool next = ShortcutHintsBar.Visibility != Visibility.Visible;
            ShortcutHintsBar.Visibility = next ? Visibility.Visible : Visibility.Collapsed;
            _settings.ShowShortcutHintsBar = next;
            _settings.Save();
            e.Handled = true;
        }
        else if (ctrl && shift && e.Key == VirtualKey.U)
        {
            OnEncryptExeClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (ctrl && shift && e.Key == VirtualKey.K)
        {
            OnOpenPasswordClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (ctrl && shift && e.Key == VirtualKey.C)
        {
            OnHashClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (ctrl && shift && e.Key == (VirtualKey)191) // Ctrl+Shift+?
        {
            OnShortcutsClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (ctrl && e.Key == (VirtualKey)188) // Ctrl+,
        {
            OnSettingsClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (ctrl && e.Key == VirtualKey.N)
        {
            OnAddClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (ctrl && e.Key == VirtualKey.E)
        {
            OnExtractClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (ctrl && e.Key == VirtualKey.T)
        {
            OnTestClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (ctrl && e.Key == VirtualKey.V && e.OriginalSource is not TextBox)
        {
            PasteClipboardItems();
            e.Handled = true;
        }
        else if ((alt && e.Key == VirtualKey.Up) || (e.Key == VirtualKey.Back && e.OriginalSource is not TextBox))
        {
            OnUpClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.F2 && e.OriginalSource is not TextBox)
        {
            OnRenameClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.F7 && e.OriginalSource is not TextBox)
        {
            OnNewFolderClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.F5)
        {
            OnRefreshClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }
}
