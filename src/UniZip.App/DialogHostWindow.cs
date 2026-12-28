using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using UniZip.App.Dialogs;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace UniZip.App;

/// <summary>
/// Frame-free WinUI 3 host used when UniZip is launched from the File Explorer context menu for
/// "Add to archive...", "Encrypt to .uzp..." and "Encrypt to EXE...".
/// The native title bar and window frame are removed, and only the rounded dialog content is shown.
/// </summary>
public sealed partial class DialogHostWindow : Window
{
    private readonly UniZipSettings _settings;
    private readonly List<string> _paths;
    private readonly string _action;
    private FrameworkElement? _currentView;
    private SizeInt32 _lastSize;

    private nint Hwnd => WindowNative.GetWindowHandle(this);

    public DialogHostWindow(UniZipSettings settings, IReadOnlyList<string> paths, string action)
    {
        InitializeComponent();
        _settings = settings;
        _paths = [.. paths];
        _action = action;

        RootGrid.RequestedTheme = settings.ThemeMode switch
        {
            AppThemeMode.Dark => ElementTheme.Dark,
            AppThemeMode.Light => ElementTheme.Light,
            _ => ElementTheme.Default
        };

        // Pure WinUI 3 window chrome setup: no native title bar, no border, no resize frame.
        ExtendsContentIntoTitleBar = true;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "UniZip.ico");
        if (File.Exists(iconPath))
            AppWindow.SetIcon(iconPath);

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

    private void ShowCompressView()
    {
        ArchiveFormat? fmt = _action == "compress-uzp" ? ArchiveFormat.Uzp : null;
        var view = new CompressDialogView(Hwnd, _paths, _settings, fmt);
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
        AttachView(view);
    }

    private void ShowEncryptorView(List<string> paths)
    {
        var view = new EncryptorDialogView(Hwnd, _settings, paths, openPasswordTabFirst: false);
        view.CloseRequested += (_, _) => Close();

        Title = LocalizationService.Get("EncryptorTitle", _settings.Language);
        AttachView(view);
    }

    private void AttachView(FrameworkElement view)
    {
        _currentView = view;
        CardBorder.Child = view;

        if (view is CompressDialogView compressView)
            SetTitleBar(compressView.TitleBarDragRegion);
        else if (view is EncryptorDialogView encryptorView)
            SetTitleBar(encryptorView.TitleBarDragRegion);

        FitToContent();
        RootGrid.Focus(FocusState.Programmatic);
    }

    private void OnEscapeInvoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        Close();
    }

    private void FitToContent()
    {
        if (_currentView == null) return;

        // Measure the dialog content without constraining it to the current window size,
        // so a wrong initial physical-pixel size can never shrink the dialog permanently.
        _currentView.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));

        double w = !double.IsNaN(_currentView.Width) ? _currentView.Width : _currentView.DesiredSize.Width;
        double h = !double.IsNaN(_currentView.Height) ? _currentView.Height : _currentView.DesiredSize.Height;
        if (double.IsNaN(w) || double.IsNaN(h) || w <= 0 || h <= 0) return;

        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;
        int targetW = (int)Math.Ceiling((w + 2) * scale);
        int targetH = (int)Math.Ceiling((h + 2) * scale);
        if (targetW == _lastSize.Width && targetH == _lastSize.Height) return;
        ResizeAndCenter(w + 2, h + 2);
    }

    private void ResizeAndCenter(double widthDip, double heightDip)
    {
        // AppWindow works in physical pixels while WinUI 3 layout uses DIPs.
        double scale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;
        var area = DisplayArea.Primary.WorkArea;
        int w = Math.Min((int)Math.Ceiling(widthDip * scale), area.Width);
        int h = Math.Min((int)Math.Ceiling(heightDip * scale), area.Height);
        if (w <= 0 || h <= 0) return;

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
