using Microsoft.UI.Xaml.Controls;
using UniZip.App.Services;
using UniZip.Core.Models;

namespace UniZip.App.Dialogs;

/// <summary>
/// Native WinUI 3 ContentDialog wrapper used when Encrypt to EXE is opened from inside MainWindow.
/// Shares <see cref="EncryptorDialogView"/> with <see cref="DialogHostWindow"/> (File Explorer context menu).
/// </summary>
public sealed partial class EncryptorDialog : ContentDialog
{
    private readonly EncryptorDialogView _body;

    public EncryptorDialog(
        nint ownerHwnd,
        UniZipSettings settings,
        IEnumerable<string>? preselectedFiles = null,
        bool openPasswordTabFirst = false,
        double hostWidth = 0,
        double hostHeight = 0)
    {
        InitializeComponent();
        CloseButtonText = LocalizationService.Get("CloseModal", settings.Language);

        _body = new EncryptorDialogView(
            ownerHwnd,
            settings,
            preselectedFiles,
            openPasswordTabFirst,
            isStandaloneWindow: false,
            hostWidth: hostWidth,
            hostHeight: hostHeight);
        Content = _body;
        _body.CloseRequested += (_, _) => Hide();
        _body.ActionBarStateChanged += (_, _) => SyncDialogButtons();
        SyncDialogButtons();
    }

    private void SyncDialogButtons()
    {
        PrimaryButtonText = _body.PrimaryActionText;
        IsPrimaryButtonEnabled = _body.IsPrimaryActionEnabled;
        SecondaryButtonText = _body.SecondaryActionText;
    }

    private async void OnDialogPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        await _body.InvokePrimaryActionAsync();
    }

    private void OnDialogSecondaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        _body.InvokeSecondaryAction();
    }
}
