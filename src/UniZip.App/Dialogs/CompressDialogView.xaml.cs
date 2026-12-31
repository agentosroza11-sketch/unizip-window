using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using UniZip.App.Services;
using UniZip.Core.Models;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;

namespace UniZip.App.Dialogs;

public sealed partial class CompressDialogView : UserControl
{
    private readonly nint _ownerHwnd;
    private readonly AppLanguage _lang;
    private readonly ObservableCollection<string> _inputs = [];
    private bool _syncingFormat;
    private CancellationTokenSource? _validationCts;

    public event EventHandler? CloseRequested;
    public event EventHandler? Completed;

    public CompressOptions? ResultOptions { get; private set; }
    public bool SwitchToEncryptExe { get; private set; }
    public List<string> SelectedInputPaths => [.. _inputs];
    public FrameworkElement TitleBarDragRegion => DragRegion;

    public CompressDialogView(
        nint ownerHwnd,
        IEnumerable<string> inputPaths,
        UniZipSettings settings,
        ArchiveFormat? overrideFormat = null,
        bool isStandaloneWindow = false,
        double hostWidth = 0,
        double hostHeight = 0)
    {
        InitializeComponent();
        _ownerHwnd = ownerHwnd;
        _lang = settings.Language;

        FontFamily = ThemeService.BuildUiFontFamily(settings);

        if (isStandaloneWindow)
        {
            HeaderGrid.Margin = new Thickness(20, 14, 14, 0);
            ArchiveTabs.Margin = new Thickness(16, 0, 16, 0);
            BodyHostGrid.Margin = new Thickness(20, 0, 14, 4);
            StandaloneFooterBorder.Visibility = Visibility.Visible;
        }
        else
        {
            RootPanel.MinWidth = hostWidth > 0 ? Math.Clamp(hostWidth - 110, 460, 610) : 580;
            RootPanel.MaxHeight = hostHeight > 0 ? Math.Clamp(hostHeight - 150, 360, 560) : 540;
            StandaloneFooterBorder.Visibility = Visibility.Collapsed;
        }

        TitleText.Text = LocalizationService.Get("CompressTitle", _lang);
        AutomationProperties.SetName(ModalCloseButton, LocalizationService.Get("CloseModal", _lang));
        PrimaryButton.Content = LocalizationService.Get("CompressBtn", _lang);
        CancelButton.Content = LocalizationService.Get("Cancel", _lang);
        GeneralTabItem.Text = LocalizationService.Get("TabGeneral", _lang);
        OutputPathBox.Header = LocalizationService.Get("LblArchiveOut", _lang);
        BrowseOutputBtn.Content = LocalizationService.Get("BrowseBtn", _lang);
        FormatCombo.Header = LocalizationService.Get("LblArchiveFmt", _lang);
        LevelCombo.Header = LocalizationService.Get("LblArchiveLvl", _lang);
        DictSizeCombo.Header = LocalizationService.Get("LblDictSize", _lang);
        SplitSizeBox.Header = LocalizationService.Get("LblSplitVolumes", _lang);
        LblArchivingOptions.Text = LocalizationService.Get("LblArchivingOptions", _lang);
        DeleteAfterCheck.Content = LocalizationService.Get("ChkDeleteAfter", _lang);
        CreateSfxCheck.Content = LocalizationService.Get("ChkCreateSfx", _lang);
        CreateSolidCheck.Content = LocalizationService.Get("ChkCreateSolid", _lang);
        TestAfterCheck.Content = LocalizationService.Get("ChkTestAfter", _lang);
        EncryptNamesCheck.Content = LocalizationService.Get("ChkEncryptNames", _lang);
        PasswordBox.Header = LocalizationService.Get("LblArchivePw", _lang);
        PasswordBox.PlaceholderText = LocalizationService.Get("PasswordPlaceholder", _lang);
        SendToEncryptExeText.Text = LocalizationService.Get("BtnSendToEncryptExe", _lang);
        QuickAddFilesBtn.Content = LocalizationService.Get("BtnAddFiles", _lang);
        QuickAddFolderBtn.Content = LocalizationService.Get("BtnAddFolder", _lang);
        AddFilesBtn.Content = LocalizationService.Get("BtnAddFiles", _lang);
        AddFolderBtn.Content = LocalizationService.Get("BtnAddFolder", _lang);
        RemoveSelectedBtn.Content = LocalizationService.Get("BtnRemoveSelected", _lang);
        ClearAllBtn.Content = LocalizationService.Get("BtnClearAll", _lang);

        InputFilesListView.ItemsSource = _inputs;
        foreach (string p in inputPaths)
        {
            if (!string.IsNullOrWhiteSpace(p) && (File.Exists(p) || Directory.Exists(p)) && !_inputs.Contains(p))
                _inputs.Add(p);
        }

        ArchiveFormat fmt = overrideFormat ?? settings.DefaultArchiveFormat;
        _syncingFormat = true;
        FormatCombo.SelectedIndex = (int)fmt;
        CreateSfxCheck.IsChecked = fmt == ArchiveFormat.SfxExe;
        _syncingFormat = false;

        LevelCombo.SelectedIndex = settings.DefaultCompressionLevel switch
        {
            CompressionLevelOption.Store => 0,
            CompressionLevelOption.Fast => 1,
            CompressionLevelOption.Normal => 2,
            CompressionLevelOption.Maximum => 3,
            _ => 4
        };

        UpdateSuggestedOutputPath(fmt);
        UpdateFilesSummary();
    }

    private void OnViewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void UpdateFilesSummary()
    {
        SummaryText.Text = LocalizationService.FormatItemsForCompress(_inputs.Count, _lang);
        FilesTabItem.Text = $"{LocalizationService.Get("TabFiles", _lang)} ({_inputs.Count})";
    }

    private void UpdateSuggestedOutputPath(ArchiveFormat fmt)
    {
        string first = _inputs.FirstOrDefault() ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        string trimmedFirst = first.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string dir = Path.GetDirectoryName(trimmedFirst) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        string baseName = _inputs.Count == 1
            ? (Directory.Exists(first)
                ? Path.GetFileName(trimmedFirst)
                : Path.GetFileNameWithoutExtension(trimmedFirst))
            : Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrWhiteSpace(baseName)) baseName = "Archive";

        OutputPathBox.Text = Path.Combine(dir, baseName + GetExtensionForFormat(fmt));
    }

    private static string GetExtensionForFormat(ArchiveFormat fmt) => fmt switch
    {
        ArchiveFormat.Zip => ".zip",
        ArchiveFormat.Tar => ".tar",
        ArchiveFormat.TarGz => ".tar.gz",
        ArchiveFormat.Uzp => ".uzp",
        ArchiveFormat.SfxExe => ".exe",
        _ => ".7z"
    };

    private void OnTabSelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (GeneralPanel == null || FilesPanel == null) return;
        bool isGeneral = sender.SelectedItem == GeneralTabItem;
        GeneralPanel.Visibility = isGeneral ? Visibility.Visible : Visibility.Collapsed;
        FilesPanel.Visibility = isGeneral ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnFormatChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingFormat || OutputPathBox == null || string.IsNullOrWhiteSpace(OutputPathBox.Text)) return;
        ArchiveFormat fmt = (ArchiveFormat)Math.Clamp(FormatCombo.SelectedIndex, 0, 5);
        _syncingFormat = true;
        if (CreateSfxCheck != null) CreateSfxCheck.IsChecked = fmt == ArchiveFormat.SfxExe;
        _syncingFormat = false;
        ReplaceOutputExtension(fmt);
    }

    private void OnSfxCheckChanged(object sender, RoutedEventArgs e)
    {
        if (_syncingFormat || FormatCombo == null) return;
        _syncingFormat = true;
        if (CreateSfxCheck.IsChecked == true)
        {
            FormatCombo.SelectedIndex = (int)ArchiveFormat.SfxExe;
            ReplaceOutputExtension(ArchiveFormat.SfxExe);
        }
        else if (FormatCombo.SelectedIndex == (int)ArchiveFormat.SfxExe)
        {
            FormatCombo.SelectedIndex = (int)ArchiveFormat.SevenZip;
            ReplaceOutputExtension(ArchiveFormat.SevenZip);
        }
        _syncingFormat = false;
    }

    private void ReplaceOutputExtension(ArchiveFormat fmt)
    {
        string cur = OutputPathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(cur)) return;
        string dir = Path.GetDirectoryName(cur) ?? "";
        string name = Path.GetFileName(cur);
        foreach (string ext in new[] { ".tar.gz", ".7z", ".zip", ".tar", ".uzp", ".exe" })
        {
            if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                name = name[..^ext.Length];
                break;
            }
        }
        OutputPathBox.Text = Path.Combine(dir, name + GetExtensionForFormat(fmt));
    }

    private async void OnBrowseOutputClick(object sender, RoutedEventArgs e)
    {
        ArchiveFormat fmt = (ArchiveFormat)Math.Clamp(FormatCombo.SelectedIndex, 0, 5);
        string ext = GetExtensionForFormat(fmt);
        var picker = new FileSavePicker();
        picker.FileTypeChoices.Add($"{fmt} Archive", [ext == ".tar.gz" ? ".gz" : ext]);
        picker.SuggestedFileName = Path.GetFileNameWithoutExtension(OutputPathBox.Text.Trim());
        InitializeWithWindow.Initialize(picker, _ownerHwnd);
        var file = await picker.PickSaveFileAsync();
        if (file != null)
            OutputPathBox.Text = file.Path;
    }

    private async void OnAddFilesClick(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, _ownerHwnd);
        var picked = await picker.PickMultipleFilesAsync();
        if (picked == null || picked.Count == 0) return;

        bool wasEmpty = _inputs.Count == 0;
        foreach (var f in picked)
        {
            if (!_inputs.Contains(f.Path))
                _inputs.Add(f.Path);
        }
        if (wasEmpty && _inputs.Count > 0)
            UpdateSuggestedOutputPath((ArchiveFormat)Math.Clamp(FormatCombo.SelectedIndex, 0, 5));
        UpdateFilesSummary();
    }

    private async void OnAddFolderClick(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, _ownerHwnd);
        var folder = await picker.PickSingleFolderAsync();
        if (folder == null) return;

        bool wasEmpty = _inputs.Count == 0;
        if (!_inputs.Contains(folder.Path))
            _inputs.Add(folder.Path);
        if (wasEmpty)
            UpdateSuggestedOutputPath((ArchiveFormat)Math.Clamp(FormatCombo.SelectedIndex, 0, 5));
        UpdateFilesSummary();
    }

    private void OnRemoveSelectedClick(object sender, RoutedEventArgs e)
    {
        foreach (string item in InputFilesListView.SelectedItems.OfType<string>().ToList())
            _inputs.Remove(item);
        UpdateFilesSummary();
    }

    private void OnClearAllClick(object sender, RoutedEventArgs e)
    {
        _inputs.Clear();
        UpdateFilesSummary();
    }

    private void OnSendToEncryptExeClick(object sender, RoutedEventArgs e)
    {
        SwitchToEncryptExe = true;
        Completed?.Invoke(this, EventArgs.Empty);
    }

    private void OnPrimaryClick(object sender, RoutedEventArgs e)
    {
        if (TrySubmit())
        {
            Completed?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool TrySubmit()
    {
        if (_inputs.Count == 0)
        {
            ShowValidation(LocalizationService.Get("ValAddAtLeastOne", _lang));
            return false;
        }

        if (string.IsNullOrWhiteSpace(OutputPathBox.Text))
        {
            ShowValidation(LocalizationService.Get("ValOutputPathRequired", _lang));
            return false;
        }

        ArchiveFormat fmt = (ArchiveFormat)Math.Clamp(FormatCombo.SelectedIndex, 0, 5);
        if (fmt == ArchiveFormat.Uzp && string.IsNullOrWhiteSpace(PasswordBox.Password))
        {
            ShowValidation(LocalizationService.Get("ValUzpPasswordRequired", _lang));
            return false;
        }

        CompressionLevelOption lvl = LevelCombo.SelectedIndex switch
        {
            0 => CompressionLevelOption.Store,
            1 => CompressionLevelOption.Fast,
            2 => CompressionLevelOption.Normal,
            3 => CompressionLevelOption.Maximum,
            _ => CompressionLevelOption.Ultra
        };

        int dictMb = 0;
        if (DictSizeCombo.SelectedItem is ComboBoxItem dictItem && int.TryParse(dictItem.Tag?.ToString(), out int parsedDict))
            dictMb = parsedDict;

        string? splitSpec = null;
        string splitRaw = SplitSizeBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(splitRaw) && int.TryParse(splitRaw, out int splitVal) && splitVal > 0)
        {
            string unit = (SplitUnitCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "m";
            splitSpec = $"{splitVal}{unit}";
        }

        ResultOptions = new CompressOptions
        {
            InputPaths = [.. _inputs],
            OutputPath = OutputPathBox.Text.Trim(),
            Format = fmt,
            Level = lvl,
            Password = PasswordBox.Password,
            EncryptFileNames = EncryptNamesCheck.IsChecked == true,
            CreateSfx = fmt == ArchiveFormat.SfxExe || CreateSfxCheck.IsChecked == true,
            DictionarySizeMb = dictMb,
            SplitVolumeSize = splitSpec,
            CreateSolid = CreateSolidCheck.IsChecked == true,
            DeleteFilesAfterArchiving = DeleteAfterCheck.IsChecked == true,
            TestAfterArchiving = TestAfterCheck.IsChecked == true
        };

        return true;
    }

    private void ShowValidation(string msg)
    {
        ValidationBar.Message = msg;
        ValidationBar.IsOpen = true;
        _validationCts?.Cancel();
        _validationCts?.Dispose();
        var cts = new CancellationTokenSource();
        _validationCts = cts;
        _ = AutoHideValidationAsync(cts.Token);
    }

    private async Task AutoHideValidationAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(5000, ct);
            ValidationBar.IsOpen = false;
        }
        catch (TaskCanceledException) { }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);
}
