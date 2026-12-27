using System.Diagnostics;
using UniZip.Core.Models;
using UniZip.Core.Services;

namespace UniZip.EncryptorStub;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        string exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        if (args.Length > 0 && args[0].Equals("--print-machine-id", StringComparison.OrdinalIgnoreCase))
        {
            if (UniversalEncryptorService.TryReadHeader(exePath, out UfePackageHeader? h, out _, out _) && h != null)
                Console.WriteLine(UniversalEncryptorService.GetExpectedUnlockId(h));
            else
                Console.WriteLine(HardwareIdService.GetMachineId(HardwareBindingFlags.SystemBios | HardwareBindingFlags.Disk));
            return;
        }

        ApplicationConfiguration.Initialize();

        if (args.Length > 0 && File.Exists(args[0]))
            exePath = args[0];

        if (!UniversalEncryptorService.TryReadHeader(exePath, out UfePackageHeader? header, out _, out _) || header == null)
        {
            MessageBox.Show(
                "This executable does not contain a UniZip encrypted payload.\nUse UniZip to encrypt files into a self-decrypting executable.",
                "UniZip Self-Decryptor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        // Auto-unlock and run if FileToExeNoPassword OR a valid DPAPI-remembered password exists (hold Shift to force dialog)
        bool shiftHeld = (Control.ModifierKeys & Keys.Shift) == Keys.Shift;
        if (!shiftHeld)
        {
            string fileKey = UniversalEncryptorService.GetExpectedUnlockId(header);
            string? savedPw = header.Mode == EncryptionMode.FileToExeNoPassword
                ? string.Empty
                : UniversalEncryptorService.TryGetRememberedPassword(header, fileKey);

            if (header.Mode == EncryptionMode.FileToExeNoPassword || !string.IsNullOrWhiteSpace(savedPw))
            {
                string runDir = Path.Combine(Path.GetTempPath(), "UniZip_Run", header.PackageId);
                var autoRes = UniversalEncryptorService.DecryptAndExtractExe(exePath, runDir, savedPw, fileKey);
                if (autoRes.Success)
                {
                    UnlockForm.LaunchExtractedFiles(runDir);
                    return;
                }
                if (!string.IsNullOrWhiteSpace(savedPw))
                    UniversalEncryptorService.ForgetRememberedPassword(header);
            }
        }

        Application.Run(new UnlockForm(exePath, header));
    }
}
