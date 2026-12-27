using Microsoft.UI.Xaml;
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
        TitleText.Text = lang == AppLanguage.Khmer ? "វាស់ល្បឿនកុំព្យូទ័រ (UniZip Benchmark)" : "UniZip Benchmark";
        CloseButtonText = LocalizationService.Get("CloseModal", lang);
        LblThreads.Text = lang == AppLanguage.Khmer ? "ចំនួន CPU Threads" : "CPU Threads";
        LblComp.Text = lang == AppLanguage.Khmer ? "ល្បឿនបង្ហាប់ (Compression)" : "Compression Speed";
        LblDecomp.Text = lang == AppLanguage.Khmer ? "ល្បឿនពន្លា (Decompression)" : "Decompression Speed";
        LblAes.Text = lang == AppLanguage.Khmer ? "ល្បឿនអ៊ិនគ្រីប AES-256-GCM" : "AES-256-GCM Speed (.uzp / EXE)";
        LblRating.Text = lang == AppLanguage.Khmer ? "ពិន្ទុសរុប (Rating)" : "Total Rating";
        RerunBtn.Content = lang == AppLanguage.Khmer ? "សាកល្បងម្តងទៀត" : "Run Again";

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
