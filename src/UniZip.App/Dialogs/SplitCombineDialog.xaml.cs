using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;

namespace UniZip.App.Dialogs;

public sealed partial class SplitCombineDialog : ContentDialog
{
    public SplitCombineDialog(string? initialFile, AppLanguage lang)
    {
        InitializeComponent();
        TitleText.Text = lang == AppLanguage.Khmer ? "បំបែក និងរួមបញ្ចូលឯកសារ (Split / Combine)" : "Split & Combine Files";
        CloseButtonText = LocalizationService.Get("CloseModal", lang);
        SourceFileBox.Header = lang == AppLanguage.Khmer ? "ឯកសារដើម (ឬ .001 សម្រាប់រួមបញ្ចូល)" : "Source File (or .001 for Combine)";
        OutputPathBox.Header = lang == AppLanguage.Khmer ? "ថតរក្សាទុក (បំបែក) / ឯកសារលទ្ធផល (រួមបញ្ចូល)" : "Output Folder (Split) / Output File (Combine)";
        VolumeSizeCombo.Header = lang == AppLanguage.Khmer ? "ទំហំភាគនីមួយៗ" : "Split Volume Size";
        SplitBtn.Content = lang == AppLanguage.Khmer ? "បំបែកឯកសារ" : "Split File";
        CombineBtn.Content = lang == AppLanguage.Khmer ? "រួមបញ្ចូល (.001)" : "Combine Volumes (.001)";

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
        long volSize = long.Parse(((VolumeSizeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString()) ?? "104857600");
        OpProgressBar.Visibility = Visibility.Visible;
        var progress = new Progress<double>(v => OpProgressBar.Value = v);
        var res = await SplitCombineService.SplitFileAsync(SourceFileBox.Text.Trim(), OutputPathBox.Text.Trim(), volSize, progress);
        OpProgressBar.Visibility = Visibility.Collapsed;
        StatusInfoBar.Severity = res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        StatusInfoBar.Message = res.Message;
        StatusInfoBar.IsOpen = true;
    }

    private async void OnCombineClick(object sender, RoutedEventArgs e)
    {
        OpProgressBar.Visibility = Visibility.Visible;
        var progress = new Progress<double>(v => OpProgressBar.Value = v);
        var res = await SplitCombineService.CombineFilesAsync(SourceFileBox.Text.Trim(), OutputPathBox.Text.Trim(), progress);
        OpProgressBar.Visibility = Visibility.Collapsed;
        StatusInfoBar.Severity = res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        StatusInfoBar.Message = res.Message;
        StatusInfoBar.IsOpen = true;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
