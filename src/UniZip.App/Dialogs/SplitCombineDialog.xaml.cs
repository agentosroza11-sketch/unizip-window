using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;

namespace UniZip.App.Dialogs;

public sealed partial class SplitCombineDialog : ContentDialog
{
    private readonly AppLanguage _lang;

    public SplitCombineDialog(string? initialFile, AppLanguage lang)
    {
        InitializeComponent();
        _lang = lang;
        TitleText.Text = LocalizationService.Get("SplitCombineTitle", lang);
        CloseButtonText = LocalizationService.Get("CloseModal", lang);
        AutomationProperties.SetName(ModalCloseButton, LocalizationService.Get("CloseModal", lang));
        SourceFileBox.Header = LocalizationService.Get("SplitSourceHeader", lang);
        OutputPathBox.Header = LocalizationService.Get("SplitOutputHeader", lang);
        VolumeSizeCombo.Header = LocalizationService.Get("SplitVolSizeHeader", lang);
        SplitBtn.Content = LocalizationService.Get("BtnSplitFile", lang);
        CombineBtn.Content = LocalizationService.Get("BtnCombineVolumes", lang);

        if (!string.IsNullOrWhiteSpace(initialFile))
        {
            SourceFileBox.Text = initialFile;
            string dir = Path.GetDirectoryName(initialFile) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            OutputPathBox.Text = initialFile.EndsWith(".001", StringComparison.OrdinalIgnoreCase)
                ? initialFile[..^4]
                : Path.Combine(dir, Path.GetFileNameWithoutExtension(initialFile) + "_parts");
        }
    }

    private async void OnSplitClick(object sender, RoutedEventArgs e)
    {
        string src = SourceFileBox.Text.Trim();
        string dst = OutputPathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(src) || string.IsNullOrWhiteSpace(dst))
        {
            StatusInfoBar.Severity = InfoBarSeverity.Warning;
            StatusInfoBar.Message = LocalizationService.Get("ValSplitInputsRequired", _lang);
            StatusInfoBar.IsOpen = true;
            return;
        }

        long volSize = long.Parse(((VolumeSizeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString()) ?? "104857600");
        SplitBtn.IsEnabled = CombineBtn.IsEnabled = false;
        OpProgressBar.Visibility = Visibility.Visible;
        try
        {
            var progress = new Progress<double>(v => OpProgressBar.Value = v);
            var res = await SplitCombineService.SplitFileAsync(src, dst, volSize, progress);
            StatusInfoBar.Severity = res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
            StatusInfoBar.Message = res.Message;
            StatusInfoBar.IsOpen = true;
        }
        finally
        {
            OpProgressBar.Visibility = Visibility.Collapsed;
            SplitBtn.IsEnabled = CombineBtn.IsEnabled = true;
        }
    }

    private async void OnCombineClick(object sender, RoutedEventArgs e)
    {
        string src = SourceFileBox.Text.Trim();
        string dst = OutputPathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(src) || string.IsNullOrWhiteSpace(dst))
        {
            StatusInfoBar.Severity = InfoBarSeverity.Warning;
            StatusInfoBar.Message = LocalizationService.Get("ValSplitInputsRequired", _lang);
            StatusInfoBar.IsOpen = true;
            return;
        }

        SplitBtn.IsEnabled = CombineBtn.IsEnabled = false;
        OpProgressBar.Visibility = Visibility.Visible;
        try
        {
            var progress = new Progress<double>(v => OpProgressBar.Value = v);
            var res = await SplitCombineService.CombineFilesAsync(src, dst, progress);
            StatusInfoBar.Severity = res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
            StatusInfoBar.Message = res.Message;
            StatusInfoBar.IsOpen = true;
        }
        finally
        {
            OpProgressBar.Visibility = Visibility.Collapsed;
            SplitBtn.IsEnabled = CombineBtn.IsEnabled = true;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
