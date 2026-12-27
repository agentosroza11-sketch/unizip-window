using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;
using Windows.ApplicationModel.DataTransfer;

namespace UniZip.App.Dialogs;

public sealed partial class HashDialog : ContentDialog
{
    private readonly string _filePath;
    private readonly AppLanguage _lang;
    private readonly CancellationTokenSource _cts = new();
    private FileHashResult? _result;

    public HashDialog(string filePath, AppLanguage lang)
    {
        InitializeComponent();
        _filePath = filePath;
        _lang = lang;

        TitleText.Text = lang == AppLanguage.Khmer ? "ពិនិត្យកូដសម្គាល់ឯកសារ (Checksum / Hash)" : "Checksum / Hash";
        CloseButtonText = LocalizationService.Get("CloseModal", lang);
        VerifyBox.Header = lang == AppLanguage.Khmer ? "ផ្ទៀងផ្ទាត់ Hash (បិទភ្ជាប់កូដ Hash ដើម្បីប្រៀបធៀប)" : "Verify / Compare Hash (paste expected hash)";
        FileInfoText.Text = $"{Path.GetFileName(filePath)} — {filePath}";

        Loaded += OnLoaded;
        Closed += (_, _) => _cts.Cancel();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var progress = new Progress<double>(pct =>
            {
                HashProgressBar.IsIndeterminate = false;
                HashProgressBar.Value = pct;
            });
            _result = await HashService.ComputeAllHashesAsync(_filePath, progress, _cts.Token);
            HashProgressBar.Value = 100;
            HashProgressBar.Visibility = Visibility.Collapsed;

            Crc32Box.Text = _result.Crc32;
            Crc64Box.Text = _result.Crc64;
            Md5Box.Text = _result.Md5;
            Sha1Box.Text = _result.Sha1;
            Sha256Box.Text = _result.Sha256;
            Sha512Box.Text = _result.Sha512;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            VerifyInfoBar.Severity = InfoBarSeverity.Error;
            VerifyInfoBar.Message = ex.Message;
            VerifyInfoBar.IsOpen = true;
        }
    }

    private void OnCopyHashClick(object sender, RoutedEventArgs e)
    {
        if (_result == null || sender is not Button btn) return;
        string val = btn.Tag?.ToString() switch
        {
            "CRC32" => _result.Crc32,
            "CRC64" => _result.Crc64,
            "MD5" => _result.Md5,
            "SHA1" => _result.Sha1,
            "SHA256" => _result.Sha256,
            "SHA512" => _result.Sha512,
            _ => string.Empty
        };
        if (string.IsNullOrEmpty(val)) return;
        var dp = new DataPackage();
        dp.SetText(val);
        Clipboard.SetContent(dp);
    }

    private void OnVerifyTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_result == null) return;
        string input = VerifyBox.Text.Trim();
        if (string.IsNullOrEmpty(input))
        {
            VerifyInfoBar.IsOpen = false;
            return;
        }

        string? matched = null;
        if (input.Equals(_result.Crc32, StringComparison.OrdinalIgnoreCase)) matched = "CRC-32";
        else if (input.Equals(_result.Crc64, StringComparison.OrdinalIgnoreCase)) matched = "CRC-64";
        else if (input.Equals(_result.Md5, StringComparison.OrdinalIgnoreCase)) matched = "MD5";
        else if (input.Equals(_result.Sha1, StringComparison.OrdinalIgnoreCase)) matched = "SHA-1";
        else if (input.Equals(_result.Sha256, StringComparison.OrdinalIgnoreCase)) matched = "SHA-256";
        else if (input.Equals(_result.Sha512, StringComparison.OrdinalIgnoreCase)) matched = "SHA-512";

        if (matched != null)
        {
            VerifyInfoBar.Severity = InfoBarSeverity.Success;
            VerifyInfoBar.Message = _lang == AppLanguage.Khmer
                ? $"ត្រឹមត្រូវ! ត្រូវគ្នាជាមួយ {matched}"
                : $"Match! Verified against {matched}.";
        }
        else
        {
            VerifyInfoBar.Severity = InfoBarSeverity.Error;
            VerifyInfoBar.Message = _lang == AppLanguage.Khmer
                ? "មិនត្រូវគ្នាជាមួយកូដ Hash ណាមួយទេ។"
                : "Does not match any computed hash.";
        }
        VerifyInfoBar.IsOpen = true;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
