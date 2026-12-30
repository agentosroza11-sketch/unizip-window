using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;

namespace UniZip.App.Dialogs;

public sealed partial class BenchmarkDialog : ContentDialog
{
    private readonly CancellationTokenSource _cts = new();

    public BenchmarkDialog(AppLanguage lang)
    {
        InitializeComponent();
        TitleText.Text = LocalizationService.Get("BenchmarkTitle", lang);
        CloseButtonText = LocalizationService.Get("CloseModal", lang);
        AutomationProperties.SetName(ModalCloseButton, LocalizationService.Get("CloseModal", lang));
        LblThreads.Text = LocalizationService.Get("BenchThreads", lang);
        LblComp.Text = LocalizationService.Get("BenchComp", lang);
        LblDecomp.Text = LocalizationService.Get("BenchDecomp", lang);
        LblAes.Text = LocalizationService.Get("BenchAes", lang);
        LblRating.Text = LocalizationService.Get("BenchRating", lang);
        RerunBtn.Content = LocalizationService.Get("BenchRerun", lang);

        var mono = ThemeService.BuildMonoFontFamily();
        ThreadsValue.FontFamily = mono;
        CompValue.FontFamily = mono;
        DecompValue.FontFamily = mono;
        AesValue.FontFamily = mono;
        RatingValue.FontFamily = mono;

        Loaded += async (_, _) => await RunAsync();
        Closed += (_, _) => _cts.Cancel();
    }

    private async Task RunAsync()
    {
        RerunBtn.IsEnabled = false;
        BenchProgressBar.Visibility = Visibility.Visible;
        try
        {
            var res = await BenchmarkService.RunBenchmarkAsync(_cts.Token);
            ThreadsValue.Text = res.ThreadCount.ToString();
            CompValue.Text = $"{res.CompressSpeedMBs:N1} MB/s";
            DecompValue.Text = $"{res.DecompressSpeedMBs:N1} MB/s";
            AesValue.Text = $"{res.AesGcmSpeedMBs:N1} MB/s";
            RatingValue.Text = $"{res.RatingMips:N0} MIPS";
        }
        catch (OperationCanceledException) { }
        finally
        {
            BenchProgressBar.Visibility = Visibility.Collapsed;
            RerunBtn.IsEnabled = true;
        }
    }

    private async void OnRerunClick(object sender, RoutedEventArgs e) => await RunAsync();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
