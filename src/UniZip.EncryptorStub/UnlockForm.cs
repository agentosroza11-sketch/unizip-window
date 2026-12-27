using System.Diagnostics;
using UniZip.Core.Models;
using UniZip.Core.Services;

namespace UniZip.EncryptorStub;

public sealed class UnlockForm : Form
{
    private readonly string _exePath;
    private readonly UfePackageHeader _header;
    private readonly string _fileKeyId;
    private readonly TextBox _fileKeyBox;
    private readonly TextBox _passwordBox;
    private readonly CheckBox _rememberCheck;
    private readonly Label _statusLabel;

    public UnlockForm(string exePath, UfePackageHeader header)
    {
        _exePath = exePath;
        _header = header;
        _fileKeyId = UniversalEncryptorService.GetExpectedUnlockId(header);

        Text = string.IsNullOrWhiteSpace(header.DialogTitle) ? "UniZip Protected File" : header.DialogTitle;
        Size = new Size(560, 390);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Color.FromArgb(248, 249, 252);

        try
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
        }
        catch { }

        var titleLabel = new Label
        {
            Text = Text,
            Font = new Font("Segoe UI Semibold", 13f),
            Location = new Point(22, 18),
            AutoSize = true
        };

        string fileNames = header.Files.Count == 1
            ? header.Files[0].RelativePath
            : $"{header.Files.Count} protected file(s)";
        string bindingInfo = header.BindingFlags == HardwareBindingFlags.None
            ? "Non-PC-Binding"
            : $"PC Protection: {header.BindingFlags}";

        var subLabel = new Label
        {
            Text = $"{fileNames}  |  {bindingInfo}" +
                   (string.IsNullOrWhiteSpace(header.ProductId) ? "" : $"  |  Product ID: {header.ProductId}"),
            ForeColor = Color.FromArgb(90, 96, 110),
            Location = new Point(22, 46),
            Size = new Size(500, 22)
        };

        var hintLabel = new Label
        {
            Text = string.IsNullOrWhiteSpace(header.DialogHint)
                ? "Send your File Key (ID Key Unlock) to the owner to generate your Open Password."
                : header.DialogHint,
            ForeColor = Color.FromArgb(65, 72, 85),
            Location = new Point(22, 74),
            Size = new Size(500, 34)
        };

        var fileKeyLabel = new Label
        {
            Text = "File Key (ID Key Unlock):",
            Font = new Font("Segoe UI Semibold", 9.5f),
            Location = new Point(22, 116),
            AutoSize = true
        };

        _fileKeyBox = new TextBox
        {
            Text = _fileKeyId,
            ReadOnly = true,
            Font = new Font("Consolas", 11f, FontStyle.Bold),
            Location = new Point(22, 140),
            Size = new Size(388, 28),
            BackColor = Color.White
        };

        var copyBtn = new Button
        {
            Text = "Copy Key",
            Location = new Point(418, 139),
            Size = new Size(102, 30),
            FlatStyle = FlatStyle.System
        };
        copyBtn.Click += (_, _) =>
        {
            Clipboard.SetText(_fileKeyId);
            _statusLabel!.Text = "File Key copied! Paste it in UniZip -> Open Password.";
            _statusLabel.ForeColor = Color.FromArgb(0, 103, 192);
        };

        var pwLabel = new Label
        {
            Text = "Open Password:",
            Font = new Font("Segoe UI Semibold", 9.5f),
            Location = new Point(22, 180),
            AutoSize = true
        };

        _passwordBox = new TextBox
        {
            Location = new Point(22, 204),
            Size = new Size(498, 28),
            Font = new Font("Consolas", 10f),
            Enabled = header.Mode != EncryptionMode.FileToExeNoPassword,
            PlaceholderText = header.Mode == EncryptionMode.FileToExeNoPassword
                ? "No password required — click Run File"
                : "Paste Open Password (UZK1-...)"
        };

        _rememberCheck = new CheckBox
        {
            Text = "Remember Open Password on this PC (enter once — saved only if valid)",
            Location = new Point(22, 238),
            Size = new Size(498, 24),
            Checked = true,
            Enabled = header.Mode != EncryptionMode.FileToExeNoPassword
        };

        _statusLabel = new Label
        {
            Text = "Enter Open Password to unlock and run.",
            ForeColor = Color.FromArgb(90, 96, 110),
            Location = new Point(22, 268),
            Size = new Size(498, 24)
        };

        // Load previously verified DPAPI password if available
        if (header.Mode != EncryptionMode.FileToExeNoPassword)
        {
            string? savedPw = UniversalEncryptorService.TryGetRememberedPassword(header, _fileKeyId);
            if (!string.IsNullOrWhiteSpace(savedPw))
            {
                byte[] expectedHash = Convert.FromBase64String(header.MasterKeyHashBase64);
                var check = UnlockPasswordService.ValidateOpenPassword(savedPw, _fileKeyId, expectedHash);
                if (check.IsValid)
                {
                    _passwordBox.Text = savedPw;
                    _statusLabel.Text = "Verified Open Password remembered (DPAPI) — click Unlock & Run File.";
                    _statusLabel.ForeColor = Color.SeaGreen;
                }
                else
                {
                    UniversalEncryptorService.ForgetRememberedPassword(header);
                }
            }
        }

        var runBtn = new Button
        {
            Text = header.Mode == EncryptionMode.FileToExeNoPassword ? "Run File" : "Unlock && Run File",
            Location = new Point(195, 304),
            Size = new Size(145, 34),
            BackColor = Color.FromArgb(0, 103, 192),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        runBtn.FlatAppearance.BorderSize = 0;
        runBtn.Click += OnUnlockAndRunClick;

        var extractBtn = new Button
        {
            Text = "Extract To...",
            Location = new Point(348, 304),
            Size = new Size(92, 34),
            FlatStyle = FlatStyle.System
        };
        extractBtn.Click += OnExtractToFolderClick;

        var closeBtn = new Button
        {
            Text = "Close",
            Location = new Point(448, 304),
            Size = new Size(72, 34),
            FlatStyle = FlatStyle.System
        };
        closeBtn.Click += (_, _) => Close();

        Controls.AddRange([
            titleLabel, subLabel, hintLabel,
            fileKeyLabel, _fileKeyBox, copyBtn,
            pwLabel, _passwordBox, _rememberCheck,
            _statusLabel, runBtn, extractBtn, closeBtn
        ]);

        AcceptButton = runBtn;
    }

    private string GetCleanedPassword() =>
        _passwordBox.Text.Trim().Replace("\r", "").Replace("\n", "");

    private void SavePasswordIfRequested(string verifiedPassword)
    {
        if (_header.Mode == EncryptionMode.FileToExeNoPassword) return;
        if (_rememberCheck.Checked)
            UniversalEncryptorService.RememberVerifiedPassword(_header, verifiedPassword, _fileKeyId);
        else
            UniversalEncryptorService.ForgetRememberedPassword(_header);
    }

    public static void LaunchExtractedFiles(string runDir)
    {
        try
        {
            string[] extractedFiles = Directory.GetFiles(runDir, "*", SearchOption.AllDirectories);
            if (extractedFiles.Length == 1)
            {
                Process.Start(new ProcessStartInfo(extractedFiles[0])
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(extractedFiles[0]) ?? runDir
                });
            }
            else if (extractedFiles.Length > 1)
            {
                Process.Start("explorer.exe", runDir);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Unlocked to:\n{runDir}\n\nCould not auto-launch: {ex.Message}", "UniZip", MessageBoxButtons.OK, MessageBoxIcon.Information);
            try { Process.Start("explorer.exe", runDir); } catch { }
        }
    }

    private void OnUnlockAndRunClick(object? sender, EventArgs e)
    {
        string pw = GetCleanedPassword();
        string runDir = Path.Combine(Path.GetTempPath(), "UniZip_Run", _header.PackageId);
        var result = UniversalEncryptorService.DecryptAndExtractExe(_exePath, runDir, pw, _fileKeyId);

        if (!result.Success)
        {
            // Never save wrong passwords
            _statusLabel.Text = result.Message;
            _statusLabel.ForeColor = Color.Crimson;
            return;
        }

        // Password verified true -> save if checkbox is checked
        SavePasswordIfRequested(pw);

        _statusLabel.Text = "Unlocked! Launching file...";
        _statusLabel.ForeColor = Color.SeaGreen;

        try
        {
            string[] extractedFiles = Directory.GetFiles(runDir, "*", SearchOption.AllDirectories);
            if (extractedFiles.Length == 1)
            {
                Process.Start(new ProcessStartInfo(extractedFiles[0])
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(extractedFiles[0]) ?? runDir
                });
            }
            else if (extractedFiles.Length > 1)
            {
                Process.Start("explorer.exe", runDir);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Unlocked to:\n{runDir}\n\nCould not auto-launch: {ex.Message}", "UniZip", MessageBoxButtons.OK, MessageBoxIcon.Information);
            try { Process.Start("explorer.exe", runDir); } catch { }
        }

        Close();
    }

    private void OnExtractToFolderClick(object? sender, EventArgs e)
    {
        using var fbd = new FolderBrowserDialog
        {
            Description = "Choose destination folder for decrypted files",
            SelectedPath = Path.GetDirectoryName(_exePath) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
        };
        if (fbd.ShowDialog(this) != DialogResult.OK)
            return;

        string pw = GetCleanedPassword();
        var result = UniversalEncryptorService.DecryptAndExtractExe(_exePath, fbd.SelectedPath, pw, _fileKeyId);

        if (result.Success)
        {
            SavePasswordIfRequested(pw);
            _statusLabel.Text = result.Message;
            _statusLabel.ForeColor = Color.SeaGreen;
            MessageBox.Show(result.Message, "UniZip Unlocked", MessageBoxButtons.OK, MessageBoxIcon.Information);
            try { Process.Start("explorer.exe", fbd.SelectedPath); } catch { }
            Close();
        }
        else
        {
            _statusLabel.Text = result.Message;
            _statusLabel.ForeColor = Color.Crimson;
        }
    }
}
