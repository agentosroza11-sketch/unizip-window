using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using UniZip.App.Controls;
using UniZip.App.Dialogs;
using UniZip.App.Helpers;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace UniZip.App;

public sealed partial class MainWindow : Window
{
    private sealed class TabWorkspaceState
    {
        public required Grid ContainerGrid { get; init; }
        public required List<BrowserPaneControl> Panes { get; init; }
        public required BrowserPaneControl ActivePane { get; set; }
    }

    private readonly UniZipSettings _settings;
    private readonly UISettings _uiSettings = new();
    private ArchiveService _archiveService;

    private List<string> _clipboardPaths = [];
    private bool _clipboardIsCut;
    private CancellationTokenSource? _toastCts;
    private bool _isCompactWidth;
    private bool _startupExecuted;
    private bool _isDialogOpen;

    public ElementTheme CurrentRequestedTheme => WindowRootGrid.RequestedTheme;

    private TabWorkspaceState? CurrentTabState =>
        (WorkspaceTabs.SelectedItem as TabViewItem)?.Tag as TabWorkspaceState;

    private BrowserPaneControl? ActivePane => CurrentTabState?.ActivePane;

    public MainWindow(IReadOnlyList<string>? initialPaths = null, string? startupAction = null)
    {
        InitializeComponent();
        _settings = App.Settings;
        _archiveService = new ArchiveService(_settings.Custom7zPath);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragRegion);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1240, 800));
        ModalWindowHelper.ApplyRoundedWindowCorners(GetHwnd());

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "UniZip.ico");
        if (File.Exists(iconPath))
            AppWindow.SetIcon(iconPath);

        _uiSettings.ColorValuesChanged += OnSystemColorValuesChanged;
        Closed += (_, _) => _uiSettings.ColorValuesChanged -= OnSystemColorValuesChanged;

        // Create initial tab
        string? firstPath = initialPaths?.FirstOrDefault();
        string? initialDir = null;
        string? initialArchive = null;
        if (!string.IsNullOrWhiteSpace(firstPath) && Directory.Exists(firstPath))
            initialDir = firstPath;
        else if (!string.IsNullOrWhiteSpace(firstPath) && File.Exists(firstPath) && ArchiveService.IsArchiveFile(firstPath) && (startupAction == null || startupAction == "open"))
        {
            initialDir = Path.GetDirectoryName(firstPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            initialArchive = firstPath;
        }
        else if (!string.IsNullOrWhiteSpace(firstPath) && File.Exists(firstPath))
            initialDir = Path.GetDirectoryName(firstPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

        CreateNewTab(initialDir);

        ApplyTheme();
        ApplyLocalization();
        UpdateEngineStatus();
        ShortcutHintsBar.Visibility = _settings.ShowShortcutHintsBar ? Visibility.Visible : Visibility.Collapsed;

        if (!string.IsNullOrEmpty(initialArchive) || (initialPaths != null && initialPaths.Count > 0 && !string.IsNullOrWhiteSpace(startupAction) && startupAction != "open"))
        {
            var capturedPaths = initialPaths?.ToList() ?? [];
            WindowRootGrid.Loaded += async (_, _) =>
            {
                if (_startupExecuted) return;
                _startupExecuted = true;
                if (!string.IsNullOrEmpty(initialArchive) && ActivePane != null)
                    await OpenArchiveInPaneAsync(ActivePane, initialArchive);
                if (capturedPaths.Count > 0 && !string.IsNullOrWhiteSpace(startupAction) && startupAction != "open")
                    await ExecuteStartupActionAsync(capturedPaths, startupAction);
            };
        }
    }

    private void OnSystemColorValuesChanged(UISettings sender, object args)
        => DispatcherQueue.TryEnqueue(ApplyTheme);

    private async Task<ContentDialogResult> ShowDialogGuardedAsync(ContentDialog dialog)
    {
        if (_isDialogOpen) return ContentDialogResult.None;
        _isDialogOpen = true;
        try
        {
            return await dialog.ShowAsync();
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private nint GetHwnd() => WindowNative.GetWindowHandle(this);

    private TabViewItem CreateNewTab(string? initialDirectory = null)
    {
        var grid = new Grid { Padding = new Thickness(2, 4, 2, 2), ColumnSpacing = 8 };
        var pane = CreatePane(initialDirectory);

        var state = new TabWorkspaceState
        {
            ContainerGrid = grid,
            Panes = [pane],
            ActivePane = pane
        };

        var tab = new TabViewItem
        {
            Header = pane.GetDisplayTitle(),
            IconSource = new FontIconSource { Glyph = "\uE8B7" },
            Content = grid,
            Tag = state
        };

        RebuildTabLayout(tab, state);
        WorkspaceTabs.TabItems.Add(tab);
        WorkspaceTabs.SelectedItem = tab;
        UpdateDualPaneIndicator();
        return tab;
    }

    private BrowserPaneControl CreatePane(string? initialDirectory = null)
    {
        var pane = new BrowserPaneControl(_settings);
        pane.UpdateEngineService(_archiveService);
        pane.ApplySettings(_settings, WindowRootGrid.RequestedTheme);
        pane.SetCompactMode(_isCompactWidth);

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
            pane.NavigateToDirectory(initialDirectory);

        pane.Activated += (_, _) => SetActivePane(pane);
        pane.LocationChanged += (_, _) =>
        {
            SyncTabHeaders();
            UpdateSelectionStatus();
        };
        pane.SelectionStateChanged += (_, _) => UpdateSelectionStatus();
        pane.ClosePaneRequested += (_, _) => ClosePane(pane);
        pane.OpenItemRequested += async (_, item) => await OpenItemInPaneAsync(pane, item);
        pane.OpenArchiveRequested += async (_, path) => await OpenArchiveInPaneAsync(pane, path);
        pane.FilesDropped += async (_, paths) => await HandleFilesDroppedAsync(pane, paths);
        pane.BannerRequested += (_, msg) => ShowBanner(msg.Severity, msg.Message);
        pane.ContextActionRequested += (_, action) => DispatchPaneContextAction(pane, action);
        return pane;
    }

    private void RebuildTabLayout(TabViewItem tab, TabWorkspaceState state)
    {
        var grid = state.ContainerGrid;
        grid.Children.Clear();
        grid.ColumnDefinitions.Clear();

        bool isMulti = state.Panes.Count > 1;
        for (int i = 0; i < state.Panes.Count; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var pane = state.Panes[i];
            Grid.SetColumn(pane, i);
            pane.SetMultiPaneState(isMulti, ReferenceEquals(pane, state.ActivePane));
            pane.SetCompactMode(_isCompactWidth || isMulti);
            grid.Children.Add(pane);
        }

        tab.Header = state.ActivePane.GetDisplayTitle();
        UpdateDualPaneIndicator();
    }

    private void SetActivePane(BrowserPaneControl pane)
    {
        foreach (TabViewItem tab in WorkspaceTabs.TabItems.OfType<TabViewItem>())
        {
            if (tab.Tag is TabWorkspaceState state && state.Panes.Contains(pane))
            {
                state.ActivePane = pane;
                bool isMulti = state.Panes.Count > 1;
                foreach (var p in state.Panes)
                    p.SetMultiPaneState(isMulti, ReferenceEquals(p, pane));
                tab.Header = pane.GetDisplayTitle();
                UpdateSelectionStatus();
                break;
            }
        }
    }

    private void ClosePane(BrowserPaneControl pane)
    {
        foreach (TabViewItem tab in WorkspaceTabs.TabItems.OfType<TabViewItem>())
        {
            if (tab.Tag is TabWorkspaceState state && state.Panes.Contains(pane))
            {
                if (state.Panes.Count <= 1) return;
                state.Panes.Remove(pane);
                if (ReferenceEquals(state.ActivePane, pane))
                    state.ActivePane = state.Panes[0];
                RebuildTabLayout(tab, state);
                UpdateSelectionStatus();
                break;
            }
        }
    }

    private void ToggleDualPaneForCurrentTab()
    {
        if (WorkspaceTabs.SelectedItem is not TabViewItem tab || tab.Tag is not TabWorkspaceState state)
            return;

        if (state.Panes.Count == 1)
        {
            string? seedDir = state.ActivePane.CurrentDirectory;
            var second = CreatePane(seedDir);
            state.Panes.Add(second);
            state.ActivePane = second;
        }
        else
        {
            while (state.Panes.Count > 1)
                state.Panes.RemoveAt(state.Panes.Count - 1);
            state.ActivePane = state.Panes[0];
        }
        RebuildTabLayout(tab, state);
        UpdateSelectionStatus();
    }

    private void UpdateDualPaneIndicator()
    {
        bool isSplit = (CurrentTabState?.Panes.Count ?? 1) > 1;
        DualPaneText.Text = isSplit ? "1×2" : "1×1";
    }

    private IEnumerable<BrowserPaneControl> EnumerateAllPanes()
    {
        foreach (TabViewItem tab in WorkspaceTabs.TabItems.OfType<TabViewItem>())
        {
            if (tab.Tag is TabWorkspaceState state)
            {
                foreach (var p in state.Panes)
                    yield return p;
            }
        }
    }

    private void SyncTabHeaders()
    {
        foreach (TabViewItem tab in WorkspaceTabs.TabItems.OfType<TabViewItem>())
        {
            if (tab.Tag is TabWorkspaceState state)
                tab.Header = state.ActivePane.GetDisplayTitle();
        }
    }

    private void DispatchPaneContextAction(BrowserPaneControl pane, string action)
    {
        SetActivePane(pane);
        var args = new RoutedEventArgs();
        switch (action)
        {
            case "open": OnOpenSelectedClick(this, args); break;
            case "add": OnAddClick(this, args); break;
            case "uzp": OnCompressUzpClick(this, args); break;
            case "encrypt-exe": OnEncryptExeClick(this, args); break;
            case "extract": OnExtractClick(this, args); break;
            case "extract-smart": OnExtractSmartClick(this, args); break;
            case "test": OnTestClick(this, args); break;
            case "hash": OnHashClick(this, args); break;
            case "split": OnSplitCombineClick(this, args); break;
            case "rename": OnRenameClick(this, args); break;
            case "copy": OnCopyClick(this, args); break;
            case "cut": OnCutClick(this, args); break;
            case "delete": OnDeleteClick(this, args); break;
            case "info": OnInfoClick(this, args); break;
        }
    }

    private void OnAddTabButtonClick(TabView sender, object args) => CreateNewTab(ActivePane?.CurrentDirectory);

    private void OnHintNewTabClick(object sender, RoutedEventArgs e) => CreateNewTab(ActivePane?.CurrentDirectory);

    private void OnHintRefreshClick(object sender, RoutedEventArgs e) => ActivePane?.Refresh();

    private void OnTabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args)
    {
        if (WorkspaceTabs.TabItems.Count <= 1)
        {
            ActivePane?.NavigateToComputerRoot();
            return;
        }
        WorkspaceTabs.TabItems.Remove(args.Tab);
        UpdateDualPaneIndicator();
        UpdateSelectionStatus();
    }

    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateDualPaneIndicator();
        UpdateSelectionStatus();
    }

    private void OnToggleDualPaneClick(object sender, RoutedEventArgs e) => ToggleDualPaneForCurrentTab();

    private void OnWindowRootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        bool compact = e.NewSize.Width < 760;
        if (compact == _isCompactWidth) return;
        _isCompactWidth = compact;

        foreach (TabViewItem tab in WorkspaceTabs.TabItems.OfType<TabViewItem>())
        {
            if (tab.Tag is TabWorkspaceState state)
            {
                bool isMulti = state.Panes.Count > 1;
                foreach (var p in state.Panes)
                    p.SetCompactMode(compact || isMulti);
            }
        }
        UpdateHintsBarText();
    }

    private void ApplyTheme()
    {
        var uiFont = ThemeService.BuildUiFontFamily(_settings);
        WindowRootGrid.Resources["ContentControlThemeFontFamily"] = uiFont;

        var monoFont = ThemeService.BuildMonoFontFamily();
        HintAddKey.FontFamily = monoFont;
        HintExtractKey.FontFamily = monoFont;
        HintEncryptKey.FontFamily = monoFont;
        HintSettingsKey.FontFamily = monoFont;
        HintShortcutsKey.FontFamily = monoFont;
        HintHideBarKey.FontFamily = monoFont;

        ThemeService.ApplyToWindow(this, WindowRootGrid, _settings, _uiSettings);
        ShortcutHintsBar.RequestedTheme = WindowRootGrid.RequestedTheme;

        ThemeToggleIcon.Glyph = _settings.ThemeMode switch
        {
            AppThemeMode.Dark => "\uE708",
            AppThemeMode.Light => "\uE706",
            _ => "\uE793"
        };

        foreach (var pane in EnumerateAllPanes())
            pane.ApplySettings(_settings, WindowRootGrid.RequestedTheme);
    }

    private void ApplyLocalization()
    {
        AppLanguage lang = _settings.Language;
        Title = "UniZip";
        TitleBarAppText.Text = LocalizationService.Get("AppTitle", lang);
        LangToggleText.Text = LocalizationService.Get("LangToggle", lang);

        AutomationProperties.SetName(DualPaneButton, LocalizationService.Get("DualPaneToggle", lang));
        AutomationProperties.SetName(LangToggleButton, LocalizationService.Get("SwitchLanguageA11y", lang));
        AutomationProperties.SetName(ThemeToggleButton, LocalizationService.Get("ThemeToggle", lang));
        AutomationProperties.SetName(ShortcutsButton, LocalizationService.Get("Help", lang));
        AutomationProperties.SetName(SettingsButton, LocalizationService.Get("Settings", lang));
        AutomationProperties.SetName(HideHintsBarButton, LocalizationService.Get("HideHintsBar", lang));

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
        ToolTipService.SetToolTip(AddBarBtn, LocalizationService.Get("TipAdd", lang));
        ToolTipService.SetToolTip(ExtractBarBtn, LocalizationService.Get("TipExtract", lang));
        ToolTipService.SetToolTip(TestBarBtn, LocalizationService.Get("TipTest", lang));
        ToolTipService.SetToolTip(CompressUzpBarBtn, LocalizationService.Get("TipUzp", lang));
        ToolTipService.SetToolTip(EncryptExeBarBtn, LocalizationService.Get("TipEncryptExe", lang));
        ToolTipService.SetToolTip(OpenPasswordBarBtn, LocalizationService.Get("TipOpenPw", lang));
        HashBarBtn.Label = LocalizationService.Get("CtxHash", lang);
        SplitCombineBarBtn.Label = LocalizationService.Get("CtxSplit", lang);
        BenchmarkBarBtn.Label = LocalizationService.Get("CtxBenchmark", lang);
        NewFolderBarBtn.Label = LocalizationService.Get("CtxNewFolder", lang);
        RenameBarBtn.Label = LocalizationService.Get("CtxRename", lang);
        SettingsBarBtn.Label = LocalizationService.Get("Settings", lang);
        ShortcutsBarBtn.Label = LocalizationService.Get("Help", lang);

        foreach (var pane in EnumerateAllPanes())
            pane.ApplyLocalization();

        SyncTabHeaders();
        UpdateHintsBarText();
        UpdateEngineStatus();
        UpdateSelectionStatus();
    }

    private void UpdateHintsBarText()
    {
        AppLanguage lang = _settings.Language;
        HintAddLabel.Text = LocalizationService.Get("HintAdd", lang);
        HintExtractLabel.Text = LocalizationService.Get("HintExtract", lang);
        HintEncryptLabel.Text = LocalizationService.Get("HintEncryptExe", lang);
        HintSettingsLabel.Text = LocalizationService.Get("HintSettings", lang);
        HintShortcutsLabel.Text = LocalizationService.Get("HintShortcuts", lang);
        HintHideBarLabel.Text = LocalizationService.Get("HintHideBar", lang);

        ToolTipService.SetToolTip(HintAddBtn, LocalizationService.Get("TipAdd", lang));
        ToolTipService.SetToolTip(HintExtractBtn, LocalizationService.Get("TipExtract", lang));
        ToolTipService.SetToolTip(HintEncryptBtn, LocalizationService.Get("TipEncryptExe", lang));
        ToolTipService.SetToolTip(HintSettingsBtn, $"{LocalizationService.Get("ScSettings", lang)} (Ctrl+,)");
        ToolTipService.SetToolTip(HintShortcutsBtn, $"{LocalizationService.Get("ScShortcuts", lang)} (Ctrl+Shift+?)");
        ToolTipService.SetToolTip(HintHideBarBtn, LocalizationService.Get("TipHideHintsBar", lang));
        ToolTipService.SetToolTip(HideHintsBarButton, LocalizationService.Get("TipHideHintsBar", lang));

        AutomationProperties.SetName(HintAddBtn, LocalizationService.Get("TipAdd", lang));
        AutomationProperties.SetName(HintExtractBtn, LocalizationService.Get("TipExtract", lang));
        AutomationProperties.SetName(HintEncryptBtn, LocalizationService.Get("TipEncryptExe", lang));
        AutomationProperties.SetName(HintSettingsBtn, LocalizationService.Get("ScSettings", lang));
        AutomationProperties.SetName(HintShortcutsBtn, LocalizationService.Get("ScShortcuts", lang));
        AutomationProperties.SetName(HintHideBarBtn, LocalizationService.Get("TipHideHintsBar", lang));
    }

    private void UpdateEngineStatus()
    {
        _archiveService = new ArchiveService(_settings.Custom7zPath);
        foreach (var pane in EnumerateAllPanes())
            pane.UpdateEngineService(_archiveService);

        string? sz = _archiveService.FindSevenZipExecutable();
        EngineStatusText.Text = sz != null
            ? LocalizationService.Get("EngineReady7z", _settings.Language)
            : LocalizationService.Get("EngineReadyManaged", _settings.Language);
    }

    private void UpdateSelectionStatus()
    {
        int selected = ActivePane?.SelectedCount ?? 0;
        int total = ActivePane?.VisibleCount ?? 0;
        SelectionStatusText.Text = LocalizationService.FormatSelected(selected, total, _settings.Language);
    }

    private List<FileSystemItem> GetSelectedItems() => ActivePane?.GetSelectedItems() ?? [];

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
        var dlg = ModalWindowHelper.CreateRoundedDialog(
            WindowRootGrid,
            _settings,
            title,
            pwBox,
            primaryButtonText: LocalizationService.Get("UnlockBtn", _settings.Language),
            closeButtonText: LocalizationService.Get("Cancel", _settings.Language),
            iconGlyph: "\uE72E");
        return await ShowDialogGuardedAsync(dlg) == ContentDialogResult.Primary ? pwBox.Password : null;
    }

    private async Task OpenArchiveInPaneAsync(BrowserPaneControl pane, string archivePath)
    {
        string? password = null;
        if (archivePath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase))
        {
            password = await PromptPasswordAsync($"{LocalizationService.Get("UnlockBtn", _settings.Language)} {Path.GetFileName(archivePath)}");
            if (password == null) return;
        }

        try
        {
            var entries = await Task.Run(() => _archiveService.ListArchiveEntries(archivePath, password));
            pane.ShowArchiveEntries(archivePath, password, entries);
        }
        catch (Exception ex) when (password == null && ex.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
        {
            password = await PromptPasswordAsync($"{LocalizationService.Get("UnlockBtn", _settings.Language)} {Path.GetFileName(archivePath)}");
            if (password == null) return;
            try
            {
                var entries = await Task.Run(() => _archiveService.ListArchiveEntries(archivePath, password));
                pane.ShowArchiveEntries(archivePath, password, entries);
            }
            catch (Exception retryEx)
            {
                ShowBanner(InfoBarSeverity.Error, $"{LocalizationService.Get("MsgOpenArchiveError", _settings.Language)} {retryEx.Message}");
            }
        }
        catch (Exception ex)
        {
            ShowBanner(InfoBarSeverity.Error, $"{LocalizationService.Get("MsgOpenArchiveError", _settings.Language)} {ex.Message}");
        }
    }

    private async Task OpenItemInPaneAsync(BrowserPaneControl pane, FileSystemItem item)
    {
        if (item.IsArchiveEntry)
        {
            ShowBanner(InfoBarSeverity.Informational, LocalizationService.Get("MsgUseExtract", _settings.Language));
            return;
        }

        if (item.IsDirectory)
        {
            pane.NavigateToDirectory(item.FullPath);
            return;
        }

        if (item.IsArchive)
        {
            await OpenArchiveInPaneAsync(pane, item.FullPath);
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

    private async Task HandleFilesDroppedAsync(BrowserPaneControl pane, List<string> paths)
    {
        if (paths.Count == 1 && File.Exists(paths[0]) && ArchiveService.IsArchiveFile(paths[0]))
        {
            await OpenArchiveInPaneAsync(pane, paths[0]);
            return;
        }
        await OpenCompressDialogWithPathsAsync(paths, null);
    }

    // --- Startup Explorer Actions ---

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
                string trimmedTarget = targetPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string dir = Path.GetDirectoryName(trimmedTarget) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string baseName = targetPaths.Count == 1
                    ? (Directory.Exists(targetPath)
                        ? Path.GetFileName(trimmedTarget)
                        : Path.GetFileNameWithoutExtension(trimmedTarget))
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
                ActivePane?.Refresh();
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
                await RunExtractWithProgressAsync(targetPath, dir, smart: true, propagateMotw: true);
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
                    pw = await PromptPasswordAsync($"{LocalizationService.Get("Test", _settings.Language)} {Path.GetFileName(targetPath)}");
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

        await RunExtractWithProgressAsync(archivePath, destinationDir, smart: false, propagateMotw: false);
    }

    private async Task RunExtractWithProgressAsync(string archivePath, string destinationDir, bool smart, bool propagateMotw)
    {
        string name = Path.GetFileName(archivePath);
        string? pw = ActivePane?.CurrentArchivePassword;
        if (archivePath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(pw))
        {
            pw = await PromptPasswordAsync($"{LocalizationService.Get("UnlockBtn", _settings.Language)} {name}");
            if (pw == null) return;
        }

        var progWin = new ArchiveProgressWindow(
            _settings,
            name,
            LocalizationService.Get("ExtractingTitle", _settings.Language));
        progWin.Activate();

        var res = await progWin.RunOperationAsync(async (progress, pause, ct) =>
        {
            ArchiveOperationResult last = new() { Success = false };
            for (int attempt = 0; ; attempt++)
            {
                last = smart
                    ? await _archiveService.ExtractSmartAsync(archivePath, destinationDir, pw, propagateMotw, ct, progress, pause)
                    : await _archiveService.ExtractArchiveAsync(archivePath, destinationDir, pw, ct, progress, pause);

                if (!last.Success && attempt < 3 && !ct.IsCancellationRequested &&
                    last.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
                {
                    pw = await progWin.PromptPasswordAsync($"{LocalizationService.Get("UnlockBtn", _settings.Language)} {name}");
                    if (pw == null) return last;
                    continue;
                }
                break;
            }
            return last;
        }, autoCloseOnSuccess: true);

        ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
        ActivePane?.Refresh();
    }

    // --- Toolbar & Action Handlers ---

    private async void OnOpenSelectedClick(object sender, RoutedEventArgs e)
    {
        if (ActivePane?.PrimarySelectedItem is FileSystemItem item)
            await OpenItemInPaneAsync(ActivePane, item);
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
        var dlg = new CompressDialog(
            GetHwnd(),
            paths,
            _settings,
            overrideFormat,
            WindowRootGrid.ActualWidth,
            WindowRootGrid.ActualHeight);
        ThemeService.ApplyToDialog(dlg, WindowRootGrid, _settings);

        await ShowDialogGuardedAsync(dlg);
        if (dlg.SwitchToEncryptExe)
        {
            await OpenEncryptorWithPathsAsync(dlg.SelectedInputPaths, openPasswordTabFirst: false);
            return;
        }

        if (dlg.ResultOptions != null)
        {
            var res = await RunCreateArchiveWithProgressAsync(dlg.ResultOptions);
            ShowBanner(res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error, res.Message);
            ActivePane?.Refresh();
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
        string? archivePath = ActivePane?.CurrentArchivePath ?? GetSelectedItems().FirstOrDefault(i => i.IsArchive)?.FullPath;
        if (string.IsNullOrEmpty(archivePath))
        {
            ShowBanner(InfoBarSeverity.Warning, LocalizationService.Get("MsgSelectArchiveExtract", _settings.Language));
            return;
        }

        await ExtractSpecificArchiveAsync(archivePath, null);
    }

    private async void OnTestClick(object sender, RoutedEventArgs e)
    {
        string? archivePath = ActivePane?.CurrentArchivePath ?? GetSelectedItems().FirstOrDefault(i => i.IsArchive)?.FullPath;
        if (string.IsNullOrEmpty(archivePath))
        {
            ShowBanner(InfoBarSeverity.Warning, LocalizationService.Get("MsgSelectArchiveTest", _settings.Language));
            return;
        }

        string? pw = ActivePane?.CurrentArchivePassword;
        if (archivePath.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(pw))
        {
            pw = await PromptPasswordAsync($"{LocalizationService.Get("Test", _settings.Language)} {Path.GetFileName(archivePath)}");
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
            ShowBanner(InfoBarSeverity.Informational, LocalizationService.FormatCopied(_clipboardPaths.Count, _settings.Language));
    }

    private void OnCutClick(object sender, RoutedEventArgs e)
    {
        _clipboardPaths = GetSelectedItems().Where(i => !i.IsArchiveEntry && !i.IsDrive).Select(i => i.FullPath).ToList();
        _clipboardIsCut = true;
        if (_clipboardPaths.Count > 0)
            ShowBanner(InfoBarSeverity.Informational, LocalizationService.FormatCut(_clipboardPaths.Count, _settings.Language));
    }

    private void PasteClipboardItems()
    {
        var pane = ActivePane;
        if (pane == null || _clipboardPaths.Count == 0 || string.IsNullOrEmpty(pane.CurrentDirectory) || !string.IsNullOrEmpty(pane.CurrentArchivePath))
            return;

        int movedOrCopied = 0;
        foreach (string src in _clipboardPaths)
        {
            try
            {
                string dest = Path.Combine(pane.CurrentDirectory, Path.GetFileName(src));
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
        ShowBanner(InfoBarSeverity.Success, LocalizationService.FormatPasted(movedOrCopied, _settings.Language));
        pane.Refresh();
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

        AppLanguage lang = _settings.Language;
        string prompt = lang == AppLanguage.Khmer
            ? $"តើអ្នកប្រាកដជាចង់លុប {targets.Count} ធាតុជាអចិន្ត្រៃយ៍មែនទេ?"
            : $"Permanently delete {targets.Count} item(s)?";

        string previewNames = string.Join("\n", targets.Take(5).Select(t => $"• {t.Name}"));
        if (targets.Count > 5)
            previewNames += $"\n• ... (+{targets.Count - 5})";

        var confirm = ModalWindowHelper.CreateDestructiveConfirmDialog(
            WindowRootGrid,
            _settings,
            LocalizationService.Get("ConfirmDeleteTitle", lang),
            prompt,
            LocalizationService.Get("DeleteTargetsSummary", lang),
            previewNames,
            destructiveButtonText: LocalizationService.Get("Delete", lang),
            cancelButtonText: LocalizationService.Get("Cancel", lang));

        if (await ShowDialogGuardedAsync(confirm) != ContentDialogResult.Primary) return;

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
        ActivePane?.Refresh();
    }

    private async void OnInfoClick(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedItems().FirstOrDefault();
        if (item == null) return;
        AppLanguage lang = _settings.Language;
        string details =
            $"{LocalizationService.Get("PropName", lang)}: {item.Name}\n" +
            $"{LocalizationService.Get("PropPath", lang)}: {item.FullPath}\n" +
            $"{LocalizationService.Get("PropType", lang)}: {item.TypeDescription}\n" +
            $"{LocalizationService.Get("PropSize", lang)}: {item.SizeDisplay}\n" +
            $"{LocalizationService.Get("PropModified", lang)}: {item.ModifiedDisplay}";
        var dlg = ModalWindowHelper.CreateRoundedDialog(
            WindowRootGrid,
            _settings,
            LocalizationService.Get("CtxProperties", lang),
            new TextBlock { Text = details, TextWrapping = TextWrapping.Wrap },
            closeButtonText: LocalizationService.Get("CloseModal", lang),
            defaultButton: ContentDialogButton.Close,
            iconGlyph: "\uE946");
        await ShowDialogGuardedAsync(dlg);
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
            var dlg = new EncryptorDialog(
                GetHwnd(),
                _settings,
                selected,
                openPasswordTabFirst: openPasswordTabFirst,
                hostWidth: WindowRootGrid.ActualWidth,
                hostHeight: WindowRootGrid.ActualHeight);
            ThemeService.ApplyToDialog(dlg, WindowRootGrid, _settings);
            await ShowDialogGuardedAsync(dlg);
            ActivePane?.Refresh();
        }
        catch (Exception ex)
        {
            ShowBanner(InfoBarSeverity.Error, $"{LocalizationService.Get("MsgEncryptorError", _settings.Language)} {ex.Message}");
        }
    }

    private async void OnOpenPasswordClick(object sender, RoutedEventArgs e)
    {
        await OpenEncryptorWithPathsAsync([], openPasswordTabFirst: true);
    }

    private async void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen) return;
        var dlg = new SettingsDialog(_settings, GetHwnd(), WindowRootGrid.ActualWidth, WindowRootGrid.ActualHeight);
        ThemeService.ApplyToDialog(dlg, WindowRootGrid, _settings);
        await ShowDialogGuardedAsync(dlg);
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
        if (_isDialogOpen) return;
        var dlg = new ShortcutsDialog(_settings.Language, WindowRootGrid.ActualWidth, WindowRootGrid.ActualHeight);
        ThemeService.ApplyToDialog(dlg, WindowRootGrid, _settings);
        await ShowDialogGuardedAsync(dlg);
    }

    private async Task ShowHashDialogAsync(string filePath)
    {
        if (_isDialogOpen) return;
        var dlg = new HashDialog(filePath, _settings.Language);
        ThemeService.ApplyToDialog(dlg, WindowRootGrid, _settings);
        await ShowDialogGuardedAsync(dlg);
    }

    private async void OnHashClick(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedItems().FirstOrDefault(i => !i.IsDirectory && !i.IsArchiveEntry && File.Exists(i.FullPath));
        if (item == null)
        {
            ShowBanner(InfoBarSeverity.Warning, LocalizationService.Get("MsgSelectFileHash", _settings.Language));
            return;
        }
        await ShowHashDialogAsync(item.FullPath);
    }

    private async void OnSplitCombineClick(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen) return;
        var item = GetSelectedItems().FirstOrDefault(i => !i.IsDirectory && !i.IsArchiveEntry && File.Exists(i.FullPath));
        var dlg = new SplitCombineDialog(item?.FullPath, _settings.Language);
        ThemeService.ApplyToDialog(dlg, WindowRootGrid, _settings);
        await ShowDialogGuardedAsync(dlg);
        ActivePane?.Refresh();
    }

    private async void OnBenchmarkClick(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen) return;
        var dlg = new BenchmarkDialog(_settings.Language);
        ThemeService.ApplyToDialog(dlg, WindowRootGrid, _settings);
        await ShowDialogGuardedAsync(dlg);
    }

    private async void OnExtractSmartClick(object sender, RoutedEventArgs e)
    {
        string? archivePath = ActivePane?.CurrentArchivePath ?? GetSelectedItems().FirstOrDefault(i => i.IsArchive)?.FullPath;
        if (string.IsNullOrEmpty(archivePath))
        {
            ShowBanner(InfoBarSeverity.Warning, LocalizationService.Get("MsgSelectArchiveExtract", _settings.Language));
            return;
        }
        string dir = Path.GetDirectoryName(archivePath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        await RunExtractWithProgressAsync(archivePath, dir, smart: true, propagateMotw: true);
    }

    private async void OnNewFolderClick(object sender, RoutedEventArgs e)
    {
        var pane = ActivePane;
        if (pane == null || string.IsNullOrEmpty(pane.CurrentDirectory) || !string.IsNullOrEmpty(pane.CurrentArchivePath)) return;
        var box = new TextBox { PlaceholderText = LocalizationService.Get("NewFolderPlaceholder", _settings.Language) };
        var dlg = ModalWindowHelper.CreateRoundedDialog(
            WindowRootGrid,
            _settings,
            LocalizationService.Get("NewFolderTitle", _settings.Language),
            box,
            primaryButtonText: LocalizationService.Get("Apply", _settings.Language),
            closeButtonText: LocalizationService.Get("Cancel", _settings.Language),
            iconGlyph: "\uE8F4");

        if (await ShowDialogGuardedAsync(dlg) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(box.Text))
        {
            try
            {
                Directory.CreateDirectory(Path.Combine(pane.CurrentDirectory, box.Text.Trim()));
                pane.Refresh();
            }
            catch (Exception ex) { ShowBanner(InfoBarSeverity.Error, ex.Message); }
        }
    }

    private async void OnRenameClick(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedItems().FirstOrDefault(i => !i.IsArchiveEntry && !i.IsDrive);
        if (item == null) return;
        var box = new TextBox { Text = item.Name };
        var dlg = ModalWindowHelper.CreateRoundedDialog(
            WindowRootGrid,
            _settings,
            LocalizationService.Get("RenameTitle", _settings.Language),
            box,
            primaryButtonText: LocalizationService.Get("Apply", _settings.Language),
            closeButtonText: LocalizationService.Get("Cancel", _settings.Language),
            iconGlyph: "\uE8AC");

        if (await ShowDialogGuardedAsync(dlg) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(box.Text))
        {
            try
            {
                string parent = Path.GetDirectoryName(item.FullPath) ?? string.Empty;
                string newPath = Path.Combine(parent, box.Text.Trim());
                if (item.IsDirectory) Directory.Move(item.FullPath, newPath);
                else File.Move(item.FullPath, newPath);
                ActivePane?.Refresh();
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

    private void AdjustFontSize(double delta, bool reset = false)
    {
        _settings.FontSize = reset ? UniZipSettings.DefaultFontSize : Math.Clamp(_settings.FontSize + delta, 8, 24);
        _settings.Save();
        ApplyTheme();
    }

    private static bool IsTextInputFocused(object? source) =>
        source is TextBox or PasswordBox or AutoSuggestBox or RichEditBox;

    private void OnWindowKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_isDialogOpen) return;

        bool ctrl = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        bool shift = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        bool alt = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        bool inTextInput = IsTextInputFocused(e.OriginalSource);

        if (ctrl && shift && e.Key == VirtualKey.H)
        {
            bool next = ShortcutHintsBar.Visibility != Visibility.Visible;
            ShortcutHintsBar.Visibility = next ? Visibility.Visible : Visibility.Collapsed;
            _settings.ShowShortcutHintsBar = next;
            _settings.Save();
            e.Handled = true;
        }
        else if (ctrl && shift && e.Key == VirtualKey.T)
        {
            CreateNewTab(ActivePane?.CurrentDirectory);
            e.Handled = true;
        }
        else if (ctrl && shift && e.Key == VirtualKey.W)
        {
            if (WorkspaceTabs.TabItems.Count > 1 && WorkspaceTabs.SelectedItem is TabViewItem currentTab)
            {
                WorkspaceTabs.TabItems.Remove(currentTab);
                UpdateDualPaneIndicator();
                UpdateSelectionStatus();
            }
            e.Handled = true;
        }
        else if (ctrl && shift && e.Key == VirtualKey.D)
        {
            ToggleDualPaneForCurrentTab();
            e.Handled = true;
        }
        else if (ctrl && e.Key == VirtualKey.Tab)
        {
            int count = WorkspaceTabs.TabItems.Count;
            if (count > 1)
            {
                int idx = WorkspaceTabs.SelectedIndex;
                WorkspaceTabs.SelectedIndex = shift ? (idx - 1 + count) % count : (idx + 1) % count;
            }
            e.Handled = true;
        }
        else if (ctrl && (e.Key == (VirtualKey)187 || e.Key == VirtualKey.Add))
        {
            AdjustFontSize(1);
            e.Handled = true;
        }
        else if (ctrl && (e.Key == (VirtualKey)189 || e.Key == VirtualKey.Subtract))
        {
            AdjustFontSize(-1);
            e.Handled = true;
        }
        else if (ctrl && (e.Key == VirtualKey.Number0 || e.Key == VirtualKey.NumberPad0))
        {
            AdjustFontSize(0, reset: true);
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
        else if (ctrl && e.Key == VirtualKey.V && !inTextInput)
        {
            PasteClipboardItems();
            e.Handled = true;
        }
        else if ((alt && e.Key == VirtualKey.Up) || (e.Key == VirtualKey.Back && !inTextInput))
        {
            ActivePane?.NavigateUp();
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.F2 && !inTextInput)
        {
            OnRenameClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.F7 && !inTextInput)
        {
            OnNewFolderClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.F5)
        {
            ActivePane?.Refresh();
            e.Handled = true;
        }
    }
}
