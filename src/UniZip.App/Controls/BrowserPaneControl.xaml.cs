using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.System;

namespace UniZip.App.Controls;

public sealed partial class BrowserPaneControl : UserControl
{
    private readonly ObservableCollection<FileSystemItem> _visibleItems = [];
    private List<FileSystemItem> _allItems = [];
    private UniZipSettings _settings;
    private ArchiveService _archiveService;
    private bool _isCompact;
    private bool _isMultiPane;
    private bool _isActivePane;

    public string? CurrentDirectory { get; private set; }
    public string? CurrentArchivePath { get; private set; }
    public string? CurrentArchivePassword { get; private set; }

    public int SelectedCount => FileBrowserList.SelectedItems.Count;
    public int VisibleCount => _visibleItems.Count;
    public FileSystemItem? PrimarySelectedItem => FileBrowserList.SelectedItem as FileSystemItem;

    public event EventHandler? Activated;
    public event EventHandler? LocationChanged;
    public event EventHandler? SelectionStateChanged;
    public event EventHandler? ClosePaneRequested;
    public event EventHandler<FileSystemItem>? OpenItemRequested;
    public event EventHandler<string>? ContextActionRequested;
    public event EventHandler<List<string>>? FilesDropped;
    public event EventHandler<(InfoBarSeverity Severity, string Message)>? BannerRequested;
    public event EventHandler<string>? OpenArchiveRequested;

    public BrowserPaneControl(UniZipSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        _archiveService = new ArchiveService(settings.Custom7zPath);
        FileBrowserList.ItemsSource = _visibleItems;

        ApplyLocalization();
        NavigateToComputerRoot();
    }

    public string GetDisplayTitle()
    {
        if (!string.IsNullOrEmpty(CurrentArchivePath))
            return Path.GetFileName(CurrentArchivePath);
        if (!string.IsNullOrEmpty(CurrentDirectory))
        {
            string trimmed = CurrentDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(trimmed);
            return string.IsNullOrEmpty(name) ? trimmed : name;
        }
        return LocalizationService.Get("Computer", _settings.Language);
    }

    public List<FileSystemItem> GetSelectedItems() =>
        FileBrowserList.SelectedItems.OfType<FileSystemItem>().ToList();

    public void UpdateEngineService(ArchiveService service) => _archiveService = service;

    public void ApplySettings(UniZipSettings settings, ElementTheme theme)
    {
        _settings = settings;
        RequestedTheme = theme;

        var uiFont = ThemeService.BuildUiFontFamily(settings);
        FontFamily = uiFont;
        FileBrowserList.FontFamily = uiFont;
        FileBrowserList.FontSize = Math.Clamp(settings.FontSize, 9, 22);

        if (ItemContextMenu != null)
        {
            ItemContextMenu.OverlayInputPassThroughElement = FileBrowserList;
            ThemeService.ApplyToFlyout(ItemContextMenu, theme);
        }

        UpdatePaneVisualState();
    }

    public void SetMultiPaneState(bool isMultiPane, bool isActive)
    {
        _isMultiPane = isMultiPane;
        _isActivePane = isActive;
        PaneHeaderBar.Visibility = isMultiPane ? Visibility.Visible : Visibility.Collapsed;
        UpdatePaneVisualState();
    }

    private void UpdatePaneVisualState()
    {
        if (_isMultiPane && _isActivePane)
        {
            PaneOuterBorder.BorderThickness = new Thickness(1.5);
            if (TryFindResource("UniZipActivePaneBorderBrush", out var brushObj) && brushObj is Brush accentBrush)
                PaneOuterBorder.BorderBrush = accentBrush;
            else
                PaneOuterBorder.BorderBrush = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"];
        }
        else
        {
            PaneOuterBorder.BorderThickness = new Thickness(1);
            PaneOuterBorder.BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"];
        }
    }

    private bool TryFindResource(string key, out object? value)
    {
        DependencyObject? cur = this;
        while (cur != null)
        {
            if (cur is FrameworkElement fe && fe.Resources.TryGetValue(key, out value))
                return true;
            cur = VisualTreeHelper.GetParent(cur);
        }
        return Application.Current.Resources.TryGetValue(key, out value);
    }

    public void SetCompactMode(bool isCompact)
    {
        if (_isCompact == isCompact) return;
        _isCompact = isCompact;

        SearchBox.Visibility = isCompact ? Visibility.Collapsed : Visibility.Visible;
        HeaderPackedCol.Width = isCompact ? new GridLength(0) : new GridLength(96);
        HeaderModifiedCol.Width = isCompact ? new GridLength(0) : new GridLength(138);
        PackedColHeader.Visibility = isCompact ? Visibility.Collapsed : Visibility.Visible;
        ModifiedColHeader.Visibility = isCompact ? Visibility.Collapsed : Visibility.Visible;

        // Swap DataTemplate column visibility by updating existing realized containers
        UpdateRealizedRowColumns();
    }

    private void UpdateRealizedRowColumns()
    {
        for (int i = 0; i < _visibleItems.Count; i++)
        {
            if (FileBrowserList.ContainerFromIndex(i) is ListViewItem item)
                ApplyCompactColumnsToContainer(item);
        }
    }

    private void ApplyCompactColumnsToContainer(ListViewItem item)
    {
        if (item.ContentTemplateRoot is Grid rowGrid && rowGrid.ColumnDefinitions.Count >= 5)
        {
            rowGrid.ColumnDefinitions[2].Width = _isCompact ? new GridLength(0) : new GridLength(96);
            rowGrid.ColumnDefinitions[3].Width = _isCompact ? new GridLength(0) : new GridLength(138);
            if (rowGrid.Children.Count >= 4)
            {
                rowGrid.Children[2].Visibility = _isCompact ? Visibility.Collapsed : Visibility.Visible;
                rowGrid.Children[3].Visibility = _isCompact ? Visibility.Collapsed : Visibility.Visible;
            }
        }
    }

    private void OnFileListContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.ItemContainer is ListViewItem item)
            ApplyCompactColumnsToContainer(item);
    }

    public void ApplyLocalization()
    {
        AppLanguage lang = _settings.Language;
        SearchBox.PlaceholderText = LocalizationService.Get("SearchPlaceholder", lang);
        NameColHeader.Text = LocalizationService.Get("ColName", lang);
        SizeColHeader.Text = LocalizationService.Get("ColSize", lang);
        PackedColHeader.Text = LocalizationService.Get("ColPacked", lang);
        ModifiedColHeader.Text = LocalizationService.Get("ColModified", lang);
        TypeColHeader.Text = LocalizationService.Get("ColType", lang);

        AutomationProperties.SetName(UpButton, LocalizationService.Get("Up", lang));
        AutomationProperties.SetName(ComputerButton, LocalizationService.Get("Computer", lang));
        AutomationProperties.SetName(RefreshButton, LocalizationService.Get("Refresh", lang));
        AutomationProperties.SetName(ClosePaneButton, LocalizationService.Get("ClosePane", lang));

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

        if (string.IsNullOrEmpty(CurrentDirectory) && string.IsNullOrEmpty(CurrentArchivePath))
            AddressBox.Text = LocalizationService.Get("Computer", lang);

        PaneHeaderTitle.Text = GetDisplayTitle();
    }

    public void NavigateToComputerRoot()
    {
        CurrentDirectory = null;
        CurrentArchivePath = null;
        CurrentArchivePassword = null;
        AddressBox.Text = LocalizationService.Get("Computer", _settings.Language);
        PaneHeaderTitle.Text = GetDisplayTitle();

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
        LocationChanged?.Invoke(this, EventArgs.Empty);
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

    public void NavigateToDirectory(string dirPath)
    {
        if (!Directory.Exists(dirPath))
        {
            BannerRequested?.Invoke(this, (InfoBarSeverity.Warning, $"{LocalizationService.Get("MsgFolderNotFound", _settings.Language)} {dirPath}"));
            return;
        }

        CurrentDirectory = dirPath;
        CurrentArchivePath = null;
        CurrentArchivePassword = null;
        AddressBox.Text = dirPath;
        PaneHeaderTitle.Text = GetDisplayTitle();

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
            BannerRequested?.Invoke(this, (InfoBarSeverity.Error, ex.Message));
        }

        SetItems(list);
        LocationChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ShowArchiveEntries(string archivePath, string? password, List<FileSystemItem> entries)
    {
        CurrentArchivePath = archivePath;
        CurrentArchivePassword = password;
        CurrentDirectory = Path.GetDirectoryName(archivePath);
        AddressBox.Text = archivePath;
        PaneHeaderTitle.Text = GetDisplayTitle();
        SetItems(entries);
        LocationChanged?.Invoke(this, EventArgs.Empty);
    }

    public void NavigateUp()
    {
        if (!string.IsNullOrEmpty(CurrentArchivePath))
        {
            string? dir = Path.GetDirectoryName(CurrentArchivePath);
            if (!string.IsNullOrEmpty(dir)) NavigateToDirectory(dir);
            else NavigateToComputerRoot();
            return;
        }

        if (string.IsNullOrEmpty(CurrentDirectory))
            return;

        DirectoryInfo? parent = Directory.GetParent(CurrentDirectory);
        if (parent != null) NavigateToDirectory(parent.FullName);
        else NavigateToComputerRoot();
    }

    public void Refresh()
    {
        if (!string.IsNullOrEmpty(CurrentArchivePath))
            OpenArchiveRequested?.Invoke(this, CurrentArchivePath);
        else if (!string.IsNullOrEmpty(CurrentDirectory))
            NavigateToDirectory(CurrentDirectory);
        else
            NavigateToComputerRoot();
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
        SelectionStateChanged?.Invoke(this, EventArgs.Empty);
        if (_isCompact)
        {
            DispatcherQueue.TryEnqueue(UpdateRealizedRowColumns);
        }
    }

    private void OnPanePointerPressed(object sender, PointerRoutedEventArgs e) => Activated?.Invoke(this, EventArgs.Empty);

    private void OnClosePaneClick(object sender, RoutedEventArgs e) => ClosePaneRequested?.Invoke(this, EventArgs.Empty);

    private void OnUpClick(object sender, RoutedEventArgs e)
    {
        Activated?.Invoke(this, EventArgs.Empty);
        NavigateUp();
    }

    private void OnComputerClick(object sender, RoutedEventArgs e)
    {
        Activated?.Invoke(this, EventArgs.Empty);
        NavigateToComputerRoot();
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        Activated?.Invoke(this, EventArgs.Empty);
        Refresh();
    }

    private void OnAddressBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        Activated?.Invoke(this, EventArgs.Empty);
        string target = AddressBox.Text.Trim();
        if (Directory.Exists(target))
            NavigateToDirectory(target);
        else if (File.Exists(target) && ArchiveService.IsArchiveFile(target))
            OpenArchiveRequested?.Invoke(this, target);
        else
            NavigateToComputerRoot();
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void OnFileListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        Activated?.Invoke(this, EventArgs.Empty);
        SelectionStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnFileListDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        Activated?.Invoke(this, EventArgs.Empty);
        if (FileBrowserList.SelectedItem is FileSystemItem item)
            OpenItemRequested?.Invoke(this, item);
    }

    private void OnFileListDragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
            e.AcceptedOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation.Copy;
    }

    private async void OnFileListDrop(object sender, DragEventArgs e)
    {
        Activated?.Invoke(this, EventArgs.Empty);
        if (!e.DataView.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.StorageItems))
            return;

        var items = await e.DataView.GetStorageItemsAsync();
        var paths = items.Select(i => i.Path).Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        if (paths.Count > 0)
            FilesDropped?.Invoke(this, paths);
    }

    private void OnCtxActionClick(object sender, RoutedEventArgs e)
    {
        Activated?.Invoke(this, EventArgs.Empty);
        if (sender is MenuFlyoutItem m && m.Tag is string tag)
            ContextActionRequested?.Invoke(this, tag);
    }
}
