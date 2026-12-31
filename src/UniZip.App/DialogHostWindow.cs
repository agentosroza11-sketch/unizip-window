using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using UniZip.App.Dialogs;
using UniZip.App.Helpers;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.Graphics;
using Windows.System;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace UniZip.App;

/// <summary>
/// Standalone native Windows 11 rounded Mica window host used when UniZip is launched from the
/// File Explorer context menu for "Add to archive...", "Encrypt to .uzp..." and "Encrypt to EXE...".
/// Uses OverlappedPresenter.SetBorderAndTitleBar(true, false) + DWMWA_WINDOW_CORNER_PREFERENCE (DWMWCP_ROUND)
/// so the window has crisp native rounded corners, drop shadow, Mica backdrop, and header dragging
/// without any square corner bleed or native caption buttons overlapping the modal close button.
/// </summary>
public sealed partial class DialogHostWindow : Window
{
    private readonly UniZipSettings _settings;
    private readonly UISettings _uiSettings = new();
    private readonly List<string> _paths;
    private readonly string _action;
    private FrameworkElement? _currentView;
    private double _desiredWidthDip = 680;
    private double _desiredHeightDip = 660;
    private SizeInt32 _lastSize;

    private nint Hwnd => WindowNative.GetWindowHandle(this);

    public DialogHostWindow(UniZipSettings settings, IReadOnlyList<string> paths, string action)
    {
        InitializeComponent();
        _settings = settings;
        _paths = [.. paths];
        _action = action;

        // Native Windows 11 border + rounded corners without the standard title bar or caption buttons.
        ExtendsContentIntoTitleBar = true;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(true, false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }
        ModalWindowHelper.ApplyRoundedWindowCorners(Hwnd);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "UniZip.ico");
        if (File.Exists(iconPath))
            AppWindow.SetIcon(iconPath);

        _uiSettings.ColorValuesChanged += OnSystemColorValuesChanged;
        Closed += (_, _) => _uiSettings.ColorValuesChanged -= OnSystemColorValuesChanged;
        ApplyTheme();

        RootGrid.Loaded += (_, _) =>
        {
            FitToContent();
            RootGrid.Focus(FocusState.Programmatic);
        };

        if (_action == "encrypt-exe")
            ShowEncryptorView(_paths);
        else
            ShowCompressView();
    }

    private void OnSystemColorValuesChanged(UISettings sender, object args)
        => DispatcherQueue.TryEnqueue(ApplyTheme);

    private void ApplyTheme()
    {
        ThemeService.ApplyToWindow(this, RootGrid, _settings, _uiSettings);
        ModalWindowHelper.ApplyRoundedWindowCorners(Hwnd);
        if (_currentView != null)
        {
            _currentView.RequestedTheme = RootGrid.RequestedTheme;
        }
    }

    private void ShowCompressView()
    {
        ArchiveFormat? fmt = _action == "compress-uzp" ? ArchiveFormat.Uzp : null;
        var view = new CompressDialogView(Hwnd, _paths, _settings, fmt, isStandaloneWindow: true);
        view.CloseRequested += (_, _) => Close();
        view.Completed += async (_, _) =>
        {
            if (view.SwitchToEncryptExe)
            {
                ShowEncryptorView(view.SelectedInputPaths);
                return;
            }

            if (view.ResultOptions != null)
                await RunArchiveAsync(view.ResultOptions);
            else
                Close();
        };

        Title = LocalizationService.Get("CompressTitle", _settings.Language);
        _desiredWidthDip = 716;
        _desiredHeightDip = 720;
        AttachView(view, view.TitleBarDragRegion);
    }

    private void ShowEncryptorView(List<string> paths)
    {
        var view = new EncryptorDialogView(Hwnd, _settings, paths, openPasswordTabFirst: false, isStandaloneWindow: true);
        view.CloseRequested += (_, _) => Close();

        Title = LocalizationService.Get("EncryptorTitle", _settings.Language);
        _desiredWidthDip = 856;
        _desiredHeightDip = 735;
        AttachView(view, view.TitleBarDragRegion);
    }

    private void AttachView(FrameworkElement view, FrameworkElement dragRegion)
    {
        _currentView = view;
        view.RequestedTheme = RootGrid.RequestedTheme;
        ModalHost.Content = view;
        ModalWindowHelper.AttachDragRegion(dragRegion, Hwnd);

        FitToContent();
        RootGrid.Focus(FocusState.Programmatic);
    }

    private void OnRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void FitToContent()
    {
        if (_currentView == null) return;

        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        double maxWorkW = (area.Width / scale) - 48;
        double maxWorkH = (area.Height / scale) - 48;

        double targetDipW = Math.Min(_desiredWidthDip, Math.Max(520, maxWorkW));
        double targetDipH = Math.Min(_desiredHeightDip, Math.Max(480, maxWorkH));

        int w = Math.Min((int)Math.Ceiling(targetDipW * scale), area.Width);
        int h = Math.Min((int)Math.Ceiling(targetDipH * scale), area.Height);
        if (w <= 0 || h <= 0) return;

        if (w == _lastSize.Width && h == _lastSize.Height) return;
        _lastSize = new SizeInt32(w, h);
        AppWindow.Resize(_lastSize);
        AppWindow.Move(new PointInt32(
            area.X + (area.Width - w) / 2,
            area.Y + (area.Height - h) / 2));
    }

    private async Task RunArchiveAsync(CompressOptions opts)
    {
        var svc = new ArchiveService(_settings.Custom7zPath);
        var progWin = new ArchiveProgressWindow(_settings, Path.GetFileName(opts.OutputPath));
        progWin.Activate();
        Close();

        await progWin.RunOperationAsync(
            (progress, pause, ct) => svc.CreateArchiveAsync(opts, progress, pause, ct),
            autoCloseOnSuccess: true);
    }
}
