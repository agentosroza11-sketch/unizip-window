using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using UniZip.App.Services;
using UniZip.Core.Models;

namespace UniZip.App.Dialogs;

public sealed partial class ShortcutsDialog : ContentDialog
{
    public ShortcutsDialog(AppLanguage lang)
    {
        InitializeComponent();
        TitleText.Text = LocalizationService.Get("ShortcutsTitle", lang);
        CloseButtonText = LocalizationService.Get("CloseModal", lang);
        ScAddText.Text = LocalizationService.Get("ScAdd", lang);
        ScExtractText.Text = LocalizationService.Get("ScExtract", lang);
        ScEncryptExeText.Text = LocalizationService.Get("ScEncryptExe", lang);
        ScOpenPwText.Text = LocalizationService.Get("ScOpenPw", lang);
        ScHashText.Text = LocalizationService.Get("ScHash", lang);
        ScTestText.Text = LocalizationService.Get("ScTest", lang);
        ScRenameText.Text = LocalizationService.Get("ScRename", lang);
        ScNewFolderText.Text = LocalizationService.Get("ScNewFolder", lang);
        ScParentText.Text = LocalizationService.Get("ScParent", lang);
        ScRefreshText.Text = LocalizationService.Get("ScRefresh", lang);
        ScSettingsText.Text = LocalizationService.Get("ScSettings", lang);
        ScHintsText.Text = LocalizationService.Get("ScHints", lang);
        ScShortcutsText.Text = LocalizationService.Get("ScShortcuts", lang);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
