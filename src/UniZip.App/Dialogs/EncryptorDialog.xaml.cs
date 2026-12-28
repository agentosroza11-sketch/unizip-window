using Microsoft.UI.Xaml.Controls;
using UniZip.Core.Models;

namespace UniZip.App.Dialogs;

/// <summary>
/// ContentDialog wrapper used when the Encrypt to EXE dialog is opened from inside MainWindow.
/// The actual dialog UI lives in <see cref="EncryptorDialogView"/> so it can also be hosted
/// directly in a frame-free WinUI 3 window from the File Explorer context menu.
/// </summary>
public sealed partial class EncryptorDialog : ContentDialog
{
    private readonly EncryptorDialogView _body;

    public EncryptorDialog(
        nint ownerHwnd,
        UniZipSettings settings,
        IEnumerable<string>? preselectedFiles = null,
        bool openPasswordTabFirst = false)
    {
        InitializeComponent();
        _body = new EncryptorDialogView(ownerHwnd, settings, preselectedFiles, openPasswordTabFirst);
        Content = _body;
        _body.CloseRequested += (_, _) => Hide();
    }
}
