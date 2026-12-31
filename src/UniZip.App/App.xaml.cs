using Microsoft.UI.Xaml;
using UniZip.App.Dialogs;
using UniZip.App.Services;
using UniZip.Core.Models;
using UniZip.Core.Services;

namespace UniZip.App;

public sealed record StartupAction(IReadOnlyList<string> Paths, string? Action);

public partial class App : Application
{
    private Window? _window;

    public static UniZipSettings Settings { get; private set; } = new();
    public static MainWindow? MainWindowInstance { get; private set; }

    public App()
    {
        InitializeComponent();
        Settings = UniZipSettings.Load();
        UnhandledException += OnUnhandledException;
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        try
        {
            string logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "UniZip");
            Directory.CreateDirectory(logDir);
            string logPath = Path.Combine(logDir, "crash.log");
            string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Message}{Environment.NewLine}{e.Exception}{Environment.NewLine}{new string('-', 60)}{Environment.NewLine}";
            File.AppendAllText(logPath, entry);
        }
        catch { }
    }

    public static void ApplyTypographyResources(UniZipSettings settings)
    {
        if (Current == null) return;
        settings.NormalizeTypography();
        var uiFont = ThemeService.BuildUiFontFamily(settings);
        var monoFont = ThemeService.BuildMonoFontFamily();
        var res = Current.Resources;
        double bodyLineHeight = settings.GetComputedLineHeight();

        res["ContentControlThemeFontFamily"] = uiFont;
        res["AppDefaultFontFamily"] = uiFont;
        res["AppMonoFontFamily"] = monoFont;
        res["ControlContentThemeFontSize"] = settings.FontSize;
        res["AppBodyFontSize"] = settings.FontSize;
        res["AppBodyLineHeight"] = bodyLineHeight;
        res["AppCaptionFontSize"] = Math.Max(9.0, settings.FontSize - 1.0);
        res["AppCaptionLineHeight"] = settings.GetComputedLineHeight(Math.Max(9.0, settings.FontSize - 1.0));
        res["AppSectionTitleFontSize"] = settings.FontSize + 2.0;
        res["AppSectionTitleLineHeight"] = settings.GetComputedLineHeight(settings.FontSize + 2.0);
        res["AppPageTitleFontSize"] = settings.FontSize + 7.0;
        res["AppPageTitleLineHeight"] = settings.GetComputedLineHeight(settings.FontSize + 7.0);

        var defaultTextStyle = new Style(typeof(Microsoft.UI.Xaml.Controls.TextBlock));
        defaultTextStyle.Setters.Add(new Setter(Microsoft.UI.Xaml.Controls.TextBlock.FontFamilyProperty, uiFont));
        defaultTextStyle.Setters.Add(new Setter(Microsoft.UI.Xaml.Controls.TextBlock.FontSizeProperty, settings.FontSize));
        defaultTextStyle.Setters.Add(new Setter(Microsoft.UI.Xaml.Controls.TextBlock.LineHeightProperty, bodyLineHeight));
        defaultTextStyle.Setters.Add(new Setter(Microsoft.UI.Xaml.Controls.TextBlock.LineStackingStrategyProperty, LineStackingStrategy.MaxHeight));
        res[typeof(Microsoft.UI.Xaml.Controls.TextBlock)] = defaultTextStyle;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ApplyTypographyResources(Settings);

        StartupAction startup = ParseStartupArgs(Environment.GetCommandLineArgs());

        // Quick archive creation from File Explorer launches the compact Creating Archive progress window directly (like WinRAR)
        if (startup.Paths.Count > 0 && (startup.Action == "quick-7z" || startup.Action == "quick-zip"))
        {
            bool isZip = startup.Action == "quick-zip";
            string first = startup.Paths[0];
            string trimmedFirst = first.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string dir = Path.GetDirectoryName(trimmedFirst) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string baseName = startup.Paths.Count == 1
                ? (Directory.Exists(first)
                    ? Path.GetFileName(trimmedFirst)
                    : Path.GetFileNameWithoutExtension(trimmedFirst))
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

        // Explorer "Extract Here / Extract Here (Smart) / Extract to <folder>" show only the progress window (no main UI)
        if (startup.Paths.Count > 0 &&
            (startup.Action == "extract-here" || startup.Action == "extract-smart" || startup.Action == "extract-folder"))
        {
            var svc = new ArchiveService(Settings.Custom7zPath);
            string action = startup.Action!;
            var archives = startup.Paths.Where(File.Exists).ToList();
            var win = new ArchiveProgressWindow(Settings, Path.GetFileName(archives.FirstOrDefault() ?? startup.Paths[0]),
                LocalizationService.Get("ExtractingTitle", Settings.Language));
            _window = win;
            win.Activate();
            _ = win.RunOperationAsync(
                (progress, pause, ct) => RunExtractAsync(win, svc, archives, action, progress, pause, ct),
                autoCloseOnSuccess: true);
            return;
        }

        // Explorer "Add to archive...", "Encrypt to .uzp..." and "Encrypt to EXE..." show only their dialog (no main UI)
        if (startup.Paths.Count > 0 &&
            (startup.Action == "compress" || startup.Action == "compress-uzp" || startup.Action == "encrypt-exe"))
        {
            _window = new DialogHostWindow(Settings, startup.Paths, startup.Action!);
            _window.Activate();
            return;
        }

        var mainWindow = new MainWindow(startup.Paths, startup.Action);
        MainWindowInstance = mainWindow;
        _window = mainWindow;
        _window.Activate();
    }

    private static async Task<ArchiveOperationResult> RunExtractAsync(
        ArchiveProgressWindow win,
        ArchiveService svc,
        List<string> archives,
        string action,
        IProgress<ArchiveProgressInfo> progress,
        ArchivePauseController pause,
        CancellationToken ct)
    {
        if (archives.Count == 0)
            return new ArchiveOperationResult { Success = false, Message = "Archive file not found." };

        ArchiveOperationResult last = new() { Success = true };
        foreach (string archive in archives)
        {
            string dir = Path.GetDirectoryName(archive) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string name = Path.GetFileName(archive);
            string? pw = null;
            bool isUzp = archive.EndsWith(".uzp", StringComparison.OrdinalIgnoreCase);
            if (isUzp)
            {
                pw = await win.PromptPasswordAsync($"{LocalizationService.Get("UnlockBtn", Settings.Language)} {name}");
                if (pw == null)
                    return new ArchiveOperationResult { Success = false, Message = LocalizationService.Get("ProgressCanceled", Settings.Language) };
            }

            for (int attempt = 0; ; attempt++)
            {
                last = action switch
                {
                    "extract-smart" => await svc.ExtractSmartAsync(archive, dir, pw, true, ct, progress, pause),
                    "extract-folder" => await svc.ExtractArchiveAsync(archive, Path.Combine(dir, Path.GetFileNameWithoutExtension(archive)), pw, ct, progress, pause),
                    _ => await svc.ExtractArchiveAsync(archive, dir, pw, ct, progress, pause)
                };

                if (!last.Success && attempt < 3 && !ct.IsCancellationRequested &&
                    last.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
                {
                    pw = await win.PromptPasswordAsync($"{LocalizationService.Get("UnlockBtn", Settings.Language)} {name}");
                    if (pw == null) return last;
                    continue;
                }
                break;
            }

            if (!last.Success) return last;
        }
        return last;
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
