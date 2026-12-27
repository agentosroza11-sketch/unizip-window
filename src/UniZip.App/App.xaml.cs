using Microsoft.UI.Xaml;
using UniZip.App.Dialogs;
using UniZip.Core.Models;
using UniZip.Core.Services;

namespace UniZip.App;

public sealed record StartupAction(IReadOnlyList<string> Paths, string? Action);

public partial class App : Application
{
    private Window? _window;

    public static UniZipSettings Settings { get; private set; } = new();

    public App()
    {
        InitializeComponent();
        Settings = UniZipSettings.Load();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        StartupAction startup = ParseStartupArgs(Environment.GetCommandLineArgs());

        // Quick archive creation from File Explorer launches the compact Creating Archive progress window directly (like WinRAR)
        if (startup.Paths.Count > 0 && (startup.Action == "quick-7z" || startup.Action == "quick-zip"))
        {
            bool isZip = startup.Action == "quick-zip";
            string first = startup.Paths[0];
            string dir = Path.GetDirectoryName(first) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string baseName = startup.Paths.Count == 1
                ? (Directory.Exists(first)
                    ? Path.GetFileName(first.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                    : Path.GetFileNameWithoutExtension(first))
                : Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(baseName)) baseName = "Archive";

            var options = new CompressOptions
            {
                InputPaths = startup.Paths.ToList(),
                OutputPath = Path.Combine(dir, baseName + (isZip ? ".zip" : ".7z")),
                Format = isZip ? ArchiveFormat.Zip : ArchiveFormat.SevenZip,
                Level = Settings.DefaultCompressionLevel
            };

            var svc = new ArchiveService(Settings.Custom7zPath);
            var progWin = new ArchiveProgressWindow(Settings, Path.GetFileName(options.OutputPath));
            _window = progWin;
            progWin.Activate();
            _ = progWin.RunOperationAsync(
                (progress, pause, ct) => svc.CreateArchiveAsync(options, progress, pause, ct),
                autoCloseOnSuccess: true);
            return;
        }

        _window = new MainWindow(startup.Paths, startup.Action);
        _window.Activate();
    }

    public static StartupAction ParseStartupArgs(string[] args)
    {
        string? action = null;
        var paths = new List<string>();

        for (int i = 1; i < args.Length; i++)
        {
            string a = args[i];
            if (action == null && a.StartsWith("--", StringComparison.Ordinal))
            {
                if (a.Equals("--cwd", StringComparison.OrdinalIgnoreCase)) { action = "open"; continue; }
                if (a.Equals("--compress", StringComparison.OrdinalIgnoreCase)) { action = "compress"; continue; }
                if (a.Equals("--compress-uzp", StringComparison.OrdinalIgnoreCase)) { action = "compress-uzp"; continue; }
                if (a.Equals("--quick-7z", StringComparison.OrdinalIgnoreCase)) { action = "quick-7z"; continue; }
                if (a.Equals("--quick-zip", StringComparison.OrdinalIgnoreCase)) { action = "quick-zip"; continue; }
                if (a.Equals("--encrypt-exe", StringComparison.OrdinalIgnoreCase)) { action = "encrypt-exe"; continue; }
                if (a.Equals("--extract", StringComparison.OrdinalIgnoreCase)) { action = "extract"; continue; }
                if (a.Equals("--extract-here", StringComparison.OrdinalIgnoreCase)) { action = "extract-here"; continue; }
                if (a.Equals("--extract-smart", StringComparison.OrdinalIgnoreCase)) { action = "extract-smart"; continue; }
                if (a.Equals("--extract-folder", StringComparison.OrdinalIgnoreCase)) { action = "extract-folder"; continue; }
                if (a.Equals("--hash", StringComparison.OrdinalIgnoreCase)) { action = "hash"; continue; }
                if (a.Equals("--test", StringComparison.OrdinalIgnoreCase)) { action = "test"; continue; }
            }

            if (a.StartsWith('@') && a.Length > 1)
            {
                string listFile = a[1..].Trim('"');
                if (File.Exists(listFile))
                {
                    foreach (string line in File.ReadAllLines(listFile))
                    {
                        string trimmed = line.Trim();
                        if (!string.IsNullOrEmpty(trimmed))
                            paths.Add(trimmed);
                    }
                    try { File.Delete(listFile); } catch { }
                }
            }
            else if (!a.StartsWith('-'))
            {
                paths.Add(a);
            }
        }

        if (paths.Count > 0 && action == null)
            action = "open";

        return new StartupAction(paths, action);
    }
}
