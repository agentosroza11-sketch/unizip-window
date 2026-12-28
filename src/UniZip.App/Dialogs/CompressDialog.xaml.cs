using Microsoft.UI.Xaml.Controls;
using UniZip.Core.Models;

namespace UniZip.App.Dialogs;

/// <summary>
/// ContentDialog wrapper used when the Add to Archive dialog is opened from inside MainWindow.
/// The actual dialog UI lives in <see cref="CompressDialogView"/> so it can also be hosted
/// directly in a frame-free WinUI 3 window from the File Explorer context menu.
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
        ArchiveFormat? overrideFormat = null)
    {
        InitializeComponent();
        _body = new CompressDialogView(ownerHwnd, inputPaths, settings, overrideFormat);
        Content = _body;
        _body.CloseRequested += (_, _) => Hide();
        _body.Completed += (_, _) => Hide();
    }
}
