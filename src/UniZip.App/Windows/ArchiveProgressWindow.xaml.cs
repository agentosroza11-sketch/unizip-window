using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using UniZip.App.Helpers;
using UniZip.App.Services;
using UniZip.Core.Models;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace UniZip.App.Dialogs;

public sealed partial class ArchiveProgressWindow : Window
{
    private readonly UniZipSettings _settings;
    private readonly UISettings _uiSettings = new();
    private readonly ArchivePauseController _pauseController = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Stopwatch _sw = new();
    private readonly DispatcherQueueTimer _elapsedTimer;
    private bool _isRunning;
    private bool _isCompleted;
    private bool _isClosed;

    public ArchiveProgressWindow(UniZipSettings settings, string archiveDisplayName, string? titleOverride = null)
    {
        InitializeComponent();
        _settings = settings;

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragRegion);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(490, 410));

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
        }
        ModalWindowHelper.ApplyRoundedWindowCorners(WindowNative.GetWindowHandle(this));

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "UniZip.ico");
        if (File.Exists(iconPath))
            AppWindow.SetIcon(iconPath);

        _uiSettings.ColorValuesChanged += OnSystemColorValuesChanged;
        ApplyTheme();

        var mono = ThemeService.BuildMonoFontFamily();
        ElapsedValueText.FontFamily = mono;
        TimeLeftValueText.FontFamily = mono;
        RatioValueText.FontFamily = mono;
        ProcessedValueText.FontFamily = mono;

        AppLanguage lang = settings.Language;
        string title = titleOverride ?? LocalizationService.Get("CreatingArchiveTitle", lang);
        Title = title;
        WindowTitleText.Text = title;
        ArchiveNameText.Text = archiveDisplayName;
        ActionLabelText.Text = LocalizationService.Get("ProgressAdding", lang);
        LblElapsed.Text = LocalizationService.Get("LblElapsedTime", lang);
        LblTimeLeft.Text = LocalizationService.Get("LblTimeLeft", lang);
        LblRatio.Text = LocalizationService.Get("LblCompressionRatio", lang);
        LblProcessed.Text = LocalizationService.Get("LblProcessed", lang);
        BackgroundBtn.Content = LocalizationService.Get("BtnBackground", lang);
        PauseResumeBtn.Content = LocalizationService.Get("BtnPause", lang);
        CancelCloseBtn.Content = LocalizationService.Get("Cancel", lang);

        _elapsedTimer = DispatcherQueue.CreateTimer();
        _elapsedTimer.Interval = TimeSpan.FromMilliseconds(500);
        _elapsedTimer.Tick += (_, _) =>
        {
            if (_isRunning && !_pauseController.IsPaused)
                ElapsedValueText.Text = FormatTimeSpan(_sw.Elapsed);
        };

        Closed += (_, _) =>
        {
            _isClosed = true;
            _uiSettings.ColorValuesChanged -= OnSystemColorValuesChanged;
            _elapsedTimer.Stop();
            if (_isRunning && !_cts.IsCancellationRequested)
            {
                _pauseController.Resume();
                try { _cts.Cancel(); } catch (ObjectDisposedException) { }
            }
            _pauseController.Dispose();
        };
    }

    private void OnSystemColorValuesChanged(UISettings sender, object args)
    {
        if (_isClosed) return;
        DispatcherQueue.TryEnqueue(ApplyTheme);
    }

    private void ApplyTheme()
    {
        if (_isClosed) return;
        ThemeService.ApplyToWindow(this, RootGrid, _settings, _uiSettings);
        ModalWindowHelper.ApplyRoundedWindowCorners(WindowNative.GetWindowHandle(this));
    }

    public async Task<ArchiveOperationResult> RunOperationAsync(
        Func<IProgress<ArchiveProgressInfo>, ArchivePauseController, CancellationToken, Task<ArchiveOperationResult>> operation,
        bool autoCloseOnSuccess = false)
    {
        _isRunning = true;
        _sw.Restart();
        _elapsedTimer.Start();

        var progress = new Progress<ArchiveProgressInfo>(UpdateUi);
        ArchiveOperationResult result;
        try
        {
            result = await operation(progress, _pauseController, _cts.Token);
        }
        catch (OperationCanceledException)
        {
            result = new ArchiveOperationResult { Success = false, Message = LocalizationService.Get("ProgressCanceled", _settings.Language) };
        }
        catch (Exception ex)
        {
            result = new ArchiveOperationResult { Success = false, Message = ex.Message };
        }
        finally
        {
            _isRunning = false;
            _isCompleted = true;
            _sw.Stop();
            _elapsedTimer.Stop();
        }

        ElapsedValueText.Text = FormatTimeSpan(_sw.Elapsed);
        BackgroundBtn.IsEnabled = false;
        PauseResumeBtn.IsEnabled = false;
        CancelCloseBtn.Content = LocalizationService.Get("CloseModal", _settings.Language);

        if (result.Success)
        {
            CurrentFileProgressBar.Value = 100;
            CurrentFilePercentText.Text = "100%";
            OverallProgressBar.Value = 100;
            ProcessedValueText.Text = "100%";
            TimeLeftValueText.Text = "00:00:00";
            ActionLabelText.Text = LocalizationService.Get("ProgressDone", _settings.Language);
            StatusInfoBar.Severity = InfoBarSeverity.Success;
            StatusInfoBar.Message = result.Message;
            StatusInfoBar.IsOpen = true;

            if (autoCloseOnSuccess)
            {
                await Task.Delay(900);
                try { Close(); } catch { }
            }
        }
        else
        {
            StatusInfoBar.Severity = InfoBarSeverity.Error;
            StatusInfoBar.Message = result.Message;
            StatusInfoBar.IsOpen = true;
        }

        return result;
    }

    private void UpdateUi(ArchiveProgressInfo info)
    {
        if (!string.IsNullOrEmpty(info.ArchiveName))
            ArchiveNameText.Text = info.ArchiveName;

        AppLanguage lang = _settings.Language;
        ActionLabelText.Text = info.ActionText switch
        {
            "adding" => LocalizationService.Get("ProgressAdding", lang),
            "encrypting (AES-256-GCM)" => LocalizationService.Get("ProgressEncryptingUzp", lang),
            "encrypting EXE (AES-256-GCM)" => LocalizationService.Get("ProgressEncryptingExe", lang),
            "testing" => LocalizationService.Get("ProgressTesting", lang),
            "extracting" => LocalizationService.Get("ProgressExtracting", lang),
            "decrypting" => LocalizationService.Get("ProgressDecrypting", lang),
            "done" => LocalizationService.Get("ProgressDone", lang),
            _ => info.ActionText
        };

        if (!string.IsNullOrEmpty(info.CurrentFile))
            CurrentFileText.Text = info.CurrentFile;

        double filePct = Math.Clamp(info.CurrentFilePercent, 0, 100);
        double overallPct = Math.Clamp(info.OverallPercent, 0, 100);

        CurrentFileProgressBar.Value = filePct;
        CurrentFilePercentText.Text = $"{(int)Math.Round(filePct)}%";

        OverallProgressBar.Value = overallPct;
        ProcessedValueText.Text = info.TotalBytes > 0
            ? $"{(int)Math.Round(overallPct)}%  ({FileSystemItem.FormatBytes(info.BytesProcessed)} / {FileSystemItem.FormatBytes(info.TotalBytes)})"
            : $"{(int)Math.Round(overallPct)}%";

        RatioValueText.Text = $"{info.CompressionRatioPercent}%";
        ElapsedValueText.Text = FormatTimeSpan(info.Elapsed > TimeSpan.Zero ? info.Elapsed : _sw.Elapsed);
        TimeLeftValueText.Text = info.EstimatedTimeLeft.HasValue
            ? FormatTimeSpan(info.EstimatedTimeLeft.Value)
            : "--:--:--";
    }

    public async Task<string?> PromptPasswordAsync(string title)
    {
        for (int i = 0; i < 100 && (!RootGrid.IsLoaded || RootGrid.XamlRoot == null); i++)
            await Task.Delay(50);

        AppLanguage lang = _settings.Language;
        var pwBox = new PasswordBox { PlaceholderText = LocalizationService.Get("PasswordPlaceholder", lang) };
        var dlg = ModalWindowHelper.CreateRoundedDialog(
            RootGrid,
            _settings,
            title,
            pwBox,
            primaryButtonText: LocalizationService.Get("UnlockBtn", lang),
            closeButtonText: LocalizationService.Get("Cancel", lang),
            iconGlyph: "\uE72E");

        _sw.Stop();
        bool ok = await dlg.ShowAsync() == ContentDialogResult.Primary;
        _sw.Start();
        return ok ? pwBox.Password : null;
    }

    private static string FormatTimeSpan(TimeSpan ts)
    {
        if (ts < TimeSpan.Zero) ts = TimeSpan.Zero;
        return $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}";
    }

    private void OnBackgroundClick(object sender, RoutedEventArgs e)
    {
        _pauseController.SetBackgroundPriority(true);
        if (AppWindow.Presenter is OverlappedPresenter presenter)
            presenter.Minimize();
    }

    private void OnPauseResumeClick(object sender, RoutedEventArgs e)
    {
        if (!_isRunning) return;
        AppLanguage lang = _settings.Language;
        if (_pauseController.IsPaused)
        {
            _pauseController.Resume();
            _sw.Start();
            PauseResumeBtn.Content = LocalizationService.Get("BtnPause", lang);
        }
        else
        {
            _pauseController.Pause();
            _sw.Stop();
            PauseResumeBtn.Content = LocalizationService.Get("BtnResume", lang);
        }
    }

    private void OnCancelCloseClick(object sender, RoutedEventArgs e)
    {
        if (_isCompleted || !_isRunning)
        {
            Close();
            return;
        }

        _pauseController.Resume();
        _cts.Cancel();
        CancelCloseBtn.IsEnabled = false;
    }
}
