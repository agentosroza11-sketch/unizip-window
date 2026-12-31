using Microsoft.UI.Xaml.Controls;
using UniZip.App.Services;
using UniZip.Core.Models;

namespace UniZip.App.Dialogs;

/// <summary>
/// Native WinUI 3 ContentDialog wrapper used when Add to Archive is opened from inside MainWindow.
/// Shares <see cref="CompressDialogView"/> with <see cref="DialogHostWindow"/> (File Explorer context menu).
/// </summary>
public sealed partial class CompressDialog : ContentDialog
{
    private readonly CompressDialogView _body;

    public CompressOptions? ResultOptions => _body.ResultOptions;
    public bool SwitchToEncryptExe => _body.SwitchToEncryptExe;
    public List<string> SelectedInputPaths => _body.SelectedInputPaths;

    public CompressDialog(
        nint ownerHwnd,
        IEnumerable<string> inputPaths,
        UniZipSettings settings,
        ArchiveFormat? overrideFormat = null,
        double hostWidth = 0,
        double hostHeight = 0)
    {
        InitializeComponent();
        PrimaryButtonText = LocalizationService.Get("CompressBtn", settings.Language);
        CloseButtonText = LocalizationService.Get("Cancel", settings.Language);

        _body = new CompressDialogView(
            ownerHwnd,
            inputPaths,
            settings,
            overrideFormat,
            isStandaloneWindow: false,
            hostWidth: hostWidth,
            hostHeight: hostHeight);
        Content = _body;
        _body.CloseRequested += (_, _) => Hide();
        _body.Completed += (_, _) => Hide();
    }

    private void OnDialogPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!_body.TrySubmit())
        {
            args.Cancel = true;
        }
    }
}
