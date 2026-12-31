using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Writers;
using UniZip.Core.Models;

namespace UniZip.Core.Services;

public sealed class ArchiveService
{
    public static readonly HashSet<string> SupportedArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".7z", ".zip", ".zipx", ".rar", ".tar", ".gz", ".gzip", ".tgz", ".bz2", ".bzip2",
        ".xz", ".txz", ".zst", ".zstd", ".tzst", ".br", ".lz4", ".lz5", ".lzma",
        ".iso", ".cab", ".wim", ".esd", ".deb", ".rpm", ".dmg", ".vhd", ".vhdx", ".nupkg",
        ".cbz", ".cbr", ".cb7", ".001", ".uzp"
    };

    private readonly string? _custom7zPath;

    public ArchiveService(string? custom7zPath = null)
    {
        _custom7zPath = custom7zPath;
    }

    public static bool IsArchiveFile(string path)
    {
        string ext = Path.GetExtension(path);
        return SupportedArchiveExtensions.Contains(ext);
    }

    public string? FindSevenZipExecutable()
    {
        if (!string.IsNullOrWhiteSpace(_custom7zPath) && File.Exists(_custom7zPath))
            return _custom7zPath;

        string baseDir = AppContext.BaseDirectory;
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] candidates =
        [
            Path.Combine(baseDir, "Assets", "7z", "7z.exe"),
            Path.Combine(baseDir, "7z.exe"),
            @"C:\Program Files\7-Zip\7z.exe",
            @"C:\Program Files (x86)\7-Zip\7z.exe",
            Path.Combine(userProfile, "scoop", "shims", "7z.exe"),
            Path.Combine(userProfile, "scoop", "apps", "7zip", "current", "7z.exe")
        ];

        return candidates.FirstOrDefault(File.Exists);
    }

    public string? FindSevenZipSfxModule()
    {
        string? exe = FindSevenZipExecutable();
        if (string.IsNullOrEmpty(exe)) return null;
        string? dir = Path.GetDirectoryName(exe);
        if (string.IsNullOrEmpty(dir)) return null;
        string sfx = Path.Combine(dir, "7z.sfx");
        return File.Exists(sfx) ? sfx : null;
    }

    public List<FileSystemItem> ListArchiveEntries(string archivePath, string? password = null)
    {
        if (Path.GetExtension(archivePath).Equals(".uzp", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(password))
                throw new UnauthorizedAccessException("Password required to browse .uzp archive.");
            return UzpCryptoService.ListUzpEntries(archivePath, password);
        }

        string? sevenZip = FindSevenZipExecutable();
        if (!string.IsNullOrEmpty(sevenZip))
        {
            try
            {
                return ListWithSevenZip(sevenZip, archivePath, password);
            }
            catch
            {
                // Fall back to SharpCompress below
            }
        }

        return ListWithSharpCompress(archivePath, password);
    }

    public async Task<ArchiveOperationResult> CreateArchiveAsync(
        CompressOptions options,
        IProgress<ArchiveProgressInfo>? progress = null,
        ArchivePauseController? pause = null,
        CancellationToken ct = default)
    {
        if (options.InputPaths.Count == 0)
            return new ArchiveOperationResult { Success = false, Message = "No input files or folders selected." };

        ArchiveOperationResult result;
        if (options.Format == ArchiveFormat.Uzp)
        {
            result = await Task.Run(() => UzpCryptoService.CreateUzpArchive(
                options.InputPaths,
                options.OutputPath,
                options.Password ?? string.Empty,
                options.Level,
                progress,
                pause,
                ct), ct);
        }
        else if (options.Format == ArchiveFormat.SfxExe || options.CreateSfx)
        {
            string? sevenZip = FindSevenZipExecutable();
            string? sfxModule = FindSevenZipSfxModule();
            if (!string.IsNullOrEmpty(sevenZip) && !string.IsNullOrEmpty(sfxModule))
            {
                result = await RunSevenZipCreateAsync(sevenZip, options, sfxModule, progress, pause, ct);
            }
            else
            {
                // Fallback: use our built-in UniZip.EncryptorStub.exe in FileToExeNoPassword SFX mode!
                var ufe = new UniversalEncryptOptions
                {
                    InputFiles = options.InputPaths,
                    OutputExePath = options.OutputPath,
                    Mode = string.IsNullOrWhiteSpace(options.Password)
                        ? EncryptionMode.FileToExeNoPassword
                        : EncryptionMode.NonPcBinding,
                    EncryptionKey = options.Password ?? string.Empty,
                    BackupOriginalAsBak = false,
                    DialogTitle = $"UniZip SFX — {Path.GetFileName(options.OutputPath)}"
                };
                result = await Task.Run(() => UniversalEncryptorService.CreateEncryptedExe(ufe, null, progress, pause, ct), ct);
            }
        }
        else if (options.Format == ArchiveFormat.TarGz)
        {
            result = await Task.Run(() => CreateWithManagedFallback(options, progress, pause, ct), ct);
        }
        else
        {
            string? sz = FindSevenZipExecutable();
            if (!string.IsNullOrEmpty(sz))
            {
                result = await RunSevenZipCreateAsync(sz, options, sfxModule: null, progress, pause, ct);
            }
            else
            {
                // Pure .NET fallback for ZIP / TAR / TAR.GZ
                result = await Task.Run(() => CreateWithManagedFallback(options, progress, pause, ct), ct);
            }
        }

        if (result.Success && options.TestAfterArchiving && !ct.IsCancellationRequested)
        {
            string testTarget = File.Exists(options.OutputPath)
                ? options.OutputPath
                : (File.Exists(options.OutputPath + ".001") ? options.OutputPath + ".001" : options.OutputPath);
            progress?.Report(new ArchiveProgressInfo
            {
                ArchiveName = Path.GetFileName(options.OutputPath),
                ActionText = "testing",
                CurrentFile = Path.GetFileName(testTarget),
                CurrentFilePercent = 50,
                OverallPercent = 98
            });
            var testRes = await TestArchiveAsync(testTarget, options.Password, ct);
            if (!testRes.Success)
            {
                return new ArchiveOperationResult
                {
                    Success = false,
                    OutputPath = options.OutputPath,
                    Message = $"Archive created, but integrity test failed: {testRes.Message}"
                };
            }
        }

        if (result.Success && options.DeleteFilesAfterArchiving && !ct.IsCancellationRequested)
        {
            foreach (string input in options.InputPaths)
            {
                try
                {
                    if (File.Exists(input)) File.Delete(input);
                    else if (Directory.Exists(input)) Directory.Delete(input, recursive: true);
                }
                catch { }
            }
        }

        return result;
    }

    public async Task<ArchiveOperationResult> ExtractArchiveAsync(
        string archivePath,
        string outputDirectory,
        string? password = null,
        CancellationToken ct = default,
        IProgress<ArchiveProgressInfo>? progress = null,
        ArchivePauseController? pause = null)
    {
        if (Path.GetExtension(archivePath).Equals(".uzp", StringComparison.OrdinalIgnoreCase))
        {
            return await Task.Run(() => UzpCryptoService.ExtractUzpArchive(archivePath, outputDirectory, password ?? string.Empty, progress, pause, ct), ct);
        }

        string archiveName = Path.GetFileName(archivePath);
        string? sevenZip = FindSevenZipExecutable();
        if (!string.IsNullOrEmpty(sevenZip))
        {
            Directory.CreateDirectory(outputDirectory);

            long totalBytes = 0;
            int totalFiles = 0;
            try
            {
                var entries = await Task.Run(() => ListArchiveEntries(archivePath, password), ct);
                totalBytes = entries.Where(e => !e.IsDirectory).Sum(e => e.Size);
                totalFiles = entries.Count(e => !e.IsDirectory);
            }
            catch { }

            var args = new List<string> { "x", "-y", "-sccUTF-8", "-bsp1", "-bb1", $"-o{outputDirectory}" };
            args.Add(string.IsNullOrEmpty(password) ? "-p-" : $"-p{password}");
            args.Add(archivePath);

            var sw = Stopwatch.StartNew();
            var psi = new ProcessStartInfo
            {
                FileName = sevenZip,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            foreach (string a in args) psi.ArgumentList.Add(a);

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {sevenZip}");
            try { proc.StandardInput.Close(); } catch { }
            pause?.AttachProcess(proc);
            using var reg = ct.Register(() =>
            {
                try { pause?.Resume(); if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
            });

            Task<string> errTask = proc.StandardError.ReadToEndAsync();
            var log = new StringBuilder();
            string currentFile = archiveName;
            int processed = 0;
            double pct = 0;
            var lineBuf = new StringBuilder();
            char[] cb = new char[512];
            int n;
            long archiveLen = 0;
            try { archiveLen = new FileInfo(archivePath).Length; } catch { }

            try
            {
                while ((n = await proc.StandardOutput.ReadAsync(cb, 0, cb.Length)) > 0)
                {
                    for (int i = 0; i < n; i++)
                    {
                        char c = cb[i];
                        if (c != '\r' && c != '\n') { lineBuf.Append(c); continue; }
                        if (lineBuf.Length == 0) continue;
                        string line = lineBuf.ToString().Trim();
                        lineBuf.Clear();
                        if (line.Length == 0) continue;

                        int pi = line.IndexOf('%');
                        if (pi > 0 && pi <= 4 && int.TryParse(line[..pi].Trim(), out int p))
                        {
                            pct = Math.Clamp(p, 0, 100);
                            int dash = line.IndexOf(" - ", pi, StringComparison.Ordinal);
                            if (dash >= 0) currentFile = line[(dash + 3)..].Trim();
                        }
                        else if (line.StartsWith("- ", StringComparison.Ordinal))
                        {
                            currentFile = line[2..].Trim();
                            processed++;
                        }
                        else
                        {
                            log.AppendLine(line);
                        }

                        long estDone = (long)(totalBytes * (pct / 100.0));
                        progress?.Report(new ArchiveProgressInfo
                        {
                            ArchiveName = archiveName,
                            ActionText = "extracting",
                            CurrentFile = currentFile,
                            CurrentFilePercent = pct >= 100 ? 100 : Math.Min(100, (pct * 3) % 100),
                            OverallPercent = pct,
                            BytesProcessed = estDone,
                            TotalBytes = totalBytes,
                            OutputBytes = estDone,
                            CompressionRatioPercent = totalBytes > 0 && archiveLen > 0 ? (int)Math.Clamp(archiveLen * 100L / totalBytes, 1, 100) : 100,
                            Elapsed = sw.Elapsed,
                            EstimatedTimeLeft = pct > 1 && pct < 100 ? TimeSpan.FromSeconds(sw.Elapsed.TotalSeconds * (100 - pct) / pct) : null,
                            ProcessedFiles = processed,
                            TotalFiles = totalFiles,
                            IsPaused = pause?.IsPaused ?? false
                        });
                    }
                }

                await proc.WaitForExitAsync(ct);
                string err = await errTask;
                pause?.AttachProcess(null);

                if (proc.ExitCode == 0)
                {
                    progress?.Report(new ArchiveProgressInfo
                    {
                        ArchiveName = archiveName,
                        ActionText = "done",
                        CurrentFile = archiveName,
                        CurrentFilePercent = 100,
                        OverallPercent = 100,
                        BytesProcessed = totalBytes,
                        TotalBytes = totalBytes,
                        CompressionRatioPercent = 100,
                        Elapsed = sw.Elapsed,
                        EstimatedTimeLeft = TimeSpan.Zero,
                        ProcessedFiles = Math.Max(processed, totalFiles),
                        TotalFiles = totalFiles,
                        IsCompleted = true
                    });
                }

                string combined = string.IsNullOrWhiteSpace(err) ? log.ToString().Trim() : $"{log}\n{err}".Trim();
                return new ArchiveOperationResult
                {
                    Success = proc.ExitCode == 0,
                    OutputPath = outputDirectory,
                    ProcessedFiles = processed,
                    Message = proc.ExitCode == 0 ? $"Extracted {archiveName} to {outputDirectory}." : combined
                };
            }
            catch (OperationCanceledException)
            {
                pause?.AttachProcess(null);
                return new ArchiveOperationResult { Success = false, Message = "Operation canceled." };
            }
        }

        progress?.Report(new ArchiveProgressInfo { ArchiveName = archiveName, ActionText = "extracting", CurrentFile = archiveName, OverallPercent = 10 });
        var fallback = await Task.Run(() => ExtractWithSharpCompress(archivePath, outputDirectory, password), ct);
        if (fallback.Success)
            progress?.Report(new ArchiveProgressInfo { ArchiveName = archiveName, ActionText = "done", CurrentFile = archiveName, CurrentFilePercent = 100, OverallPercent = 100, CompressionRatioPercent = 100, EstimatedTimeLeft = TimeSpan.Zero, IsCompleted = true });
        return fallback;
    }

    public async Task<ArchiveOperationResult> ExtractSmartAsync(
        string archivePath,
        string baseDirectory,
        string? password = null,
        bool propagateMotw = true,
        CancellationToken ct = default,
        IProgress<ArchiveProgressInfo>? progress = null,
        ArchivePauseController? pause = null)
    {
        string targetDir = baseDirectory;
        try
        {
            var entries = await Task.Run(() => ListArchiveEntries(archivePath, password), ct);
            var topLevel = entries
                .Select(e => e.Name.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault())
                .Where(n => !string.IsNullOrEmpty(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (topLevel.Count != 1)
            {
                string folderName = Path.GetFileNameWithoutExtension(archivePath);
                targetDir = Path.Combine(baseDirectory, folderName);
            }
        }
        catch
        {
            targetDir = Path.Combine(baseDirectory, Path.GetFileNameWithoutExtension(archivePath));
        }

        var result = await ExtractArchiveAsync(archivePath, targetDir, password, ct, progress, pause);
        if (result.Success && propagateMotw)
            PropagateMarkOfTheWeb(archivePath, targetDir);

        return result;
    }

    public static void PropagateMarkOfTheWeb(string sourceArchivePath, string extractedDirectory)
    {
        try
        {
            string zonePath = sourceArchivePath + ":Zone.Identifier";
            if (!File.Exists(zonePath)) return;
            string zoneContent = File.ReadAllText(zonePath);
            if (string.IsNullOrWhiteSpace(zoneContent) || !Directory.Exists(extractedDirectory)) return;

            foreach (string file in Directory.EnumerateFiles(extractedDirectory, "*", SearchOption.AllDirectories))
            {
                try { File.WriteAllText(file + ":Zone.Identifier", zoneContent); } catch { }
            }
        }
        catch { }
    }

    public async Task<ArchiveOperationResult> TestArchiveAsync(string archivePath, string? password = null, CancellationToken ct = default)
    {
        if (Path.GetExtension(archivePath).Equals(".uzp", StringComparison.OrdinalIgnoreCase))
        {
            return await Task.Run(() =>
            {
                bool ok = UzpCryptoService.TestUzpArchive(archivePath, password ?? string.Empty, out string msg);
                return new ArchiveOperationResult { Success = ok, Message = msg };
            }, ct);
        }

        string? sevenZip = FindSevenZipExecutable();
        if (!string.IsNullOrEmpty(sevenZip))
        {
            var args = new List<string> { "t", "-sccUTF-8" };
            args.Add(string.IsNullOrEmpty(password) ? "-p-" : $"-p{password}");
            args.Add(archivePath);

            var (code, output) = await RunProcessAsync(sevenZip, args, ct);
            return new ArchiveOperationResult
            {
                Success = code == 0,
                Message = code == 0 ? $"Archive OK: {Path.GetFileName(archivePath)}" : output
            };
        }

        return await Task.Run(() =>
        {
            try
            {
                var items = ListWithSharpCompress(archivePath, password);
                return new ArchiveOperationResult { Success = true, Message = $"Archive OK ({items.Count} entries)." };
            }
            catch (Exception ex)
            {
                return new ArchiveOperationResult { Success = false, Message = ex.Message };
            }
        }, ct);
    }

    private static (long TotalBytes, int TotalFiles) MeasureInputs(IReadOnlyList<string> inputs)
    {
        long total = 0;
        int count = 0;
        foreach (string input in inputs)
        {
            if (File.Exists(input))
            {
                try { total += new FileInfo(input).Length; count++; } catch { }
            }
            else if (Directory.Exists(input))
            {
                try
                {
                    foreach (string f in Directory.EnumerateFiles(input, "*", SearchOption.AllDirectories))
                    {
                        try { total += new FileInfo(f).Length; count++; } catch { }
                    }
                }
                catch { }
            }
        }
        return (total, count);
    }

    private async Task<ArchiveOperationResult> RunSevenZipCreateAsync(
        string sevenZipExe,
        CompressOptions options,
        string? sfxModule,
        IProgress<ArchiveProgressInfo>? progress,
        ArchivePauseController? pause,
        CancellationToken ct)
    {
        string? outDir = Path.GetDirectoryName(options.OutputPath);
        if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

        var (totalBytes, totalFiles) = await Task.Run(() => MeasureInputs(options.InputPaths), ct);
        string archiveName = Path.GetFileName(options.OutputPath);

        var args = new List<string> { "a", "-y", "-sccUTF-8", "-bsp1", "-bb1" };
        if (!string.IsNullOrEmpty(sfxModule))
        {
            args.Add($"-sfx{sfxModule}");
        }
        else
        {
            string typeFlag = options.Format switch
            {
                ArchiveFormat.Zip => "-tzip",
                ArchiveFormat.Tar => "-ttar",
                ArchiveFormat.TarGz => "-tgzip",
                _ => "-t7z"
            };
            args.Add(typeFlag);
        }

        args.Add($"-mx={(int)options.Level}");

        if (options.DictionarySizeMb > 0 && (options.Format == ArchiveFormat.SevenZip || options.Format == ArchiveFormat.SfxExe))
            args.Add($"-md={options.DictionarySizeMb}m");

        if (options.Format == ArchiveFormat.SevenZip)
            args.Add(options.CreateSolid ? "-ms=on" : "-ms=off");

        if (!string.IsNullOrWhiteSpace(options.SplitVolumeSize))
            args.Add($"-v{options.SplitVolumeSize.Trim()}");

        if (!string.IsNullOrEmpty(options.Password))
        {
            args.Add($"-p{options.Password}");
            if (options.EncryptFileNames && (options.Format == ArchiveFormat.SevenZip || options.Format == ArchiveFormat.SfxExe))
                args.Add("-mhe=on");
        }

        args.Add(options.OutputPath);
        args.AddRange(options.InputPaths);

        var sw = Stopwatch.StartNew();
        var psi = new ProcessStartInfo
        {
            FileName = sevenZipExe,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (string arg in args) psi.ArgumentList.Add(arg);

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {sevenZipExe}");
        pause?.AttachProcess(proc);

        using var reg = ct.Register(() =>
        {
            try
            {
                pause?.Resume();
                if (!proc.HasExited) proc.Kill(entireProcessTree: true);
            }
            catch { }
        });

        Task<string> stdErrTask = proc.StandardError.ReadToEndAsync();
        var outLog = new StringBuilder();
        string currentFile = archiveName;
        int processedFiles = 0;
        double overallPct = 0;

        try
        {
            var reader = proc.StandardOutput;
            var lineBuf = new StringBuilder();
            char[] charBuf = new char[512];
            int n;
            while ((n = await reader.ReadAsync(charBuf, 0, charBuf.Length)) > 0)
            {
                for (int i = 0; i < n; i++)
                {
                    char c = charBuf[i];
                    if (c == '\r' || c == '\n')
                    {
                        if (lineBuf.Length > 0)
                        {
                            string line = lineBuf.ToString().Trim();
                            lineBuf.Clear();
                            if (line.Length == 0) continue;

                            // Parse 7z "-bsp1 -bb1" progress lines, e.g. " 42% 15 + folder\file.dll" or "+ folder\file.dll"
                            int pctIdx = line.IndexOf('%');
                            if (pctIdx > 0 && pctIdx <= 4 && int.TryParse(line[..pctIdx].Trim(), out int pct))
                            {
                                overallPct = Math.Clamp(pct, 0, 100);
                                int plusIdx = line.IndexOf("+ ", pctIdx, StringComparison.Ordinal);
                                if (plusIdx >= 0)
                                    currentFile = line[(plusIdx + 2)..].Trim();
                            }
                            else if (line.StartsWith("+ ", StringComparison.Ordinal))
                            {
                                currentFile = line[2..].Trim();
                                processedFiles++;
                            }
                            else
                            {
                                outLog.AppendLine(line);
                            }

                            long outBytes = 0;
                            try
                            {
                                if (File.Exists(options.OutputPath))
                                    outBytes = new FileInfo(options.OutputPath).Length;
                            }
                            catch { }

                            long estProcessed = (long)(totalBytes * (overallPct / 100.0));
                            int ratio = (estProcessed > 0 && outBytes > 0)
                                ? (int)Math.Clamp(outBytes * 100L / estProcessed, 1, 100)
                                : 100;
                            TimeSpan? eta = overallPct > 1.0 && overallPct < 100.0
                                ? TimeSpan.FromSeconds(sw.Elapsed.TotalSeconds * (100.0 - overallPct) / overallPct)
                                : null;

                            progress?.Report(new ArchiveProgressInfo
                            {
                                ArchiveName = archiveName,
                                ActionText = "adding",
                                CurrentFile = currentFile,
                                CurrentFilePercent = overallPct >= 100 ? 100 : Math.Min(100, (overallPct * 3) % 100),
                                OverallPercent = overallPct,
                                BytesProcessed = estProcessed,
                                TotalBytes = totalBytes,
                                OutputBytes = outBytes,
                                CompressionRatioPercent = ratio,
                                Elapsed = sw.Elapsed,
                                EstimatedTimeLeft = eta,
                                ProcessedFiles = processedFiles,
                                TotalFiles = totalFiles,
                                IsPaused = pause?.IsPaused ?? false
                            });
                        }
                    }
                    else
                    {
                        lineBuf.Append(c);
                    }
                }
            }

            await proc.WaitForExitAsync(ct);
            string errText = await stdErrTask;
            pause?.AttachProcess(null);

            if (proc.ExitCode == 0)
            {
                long finalOut = 0;
                try { if (File.Exists(options.OutputPath)) finalOut = new FileInfo(options.OutputPath).Length; } catch { }
                int finalRatio = totalBytes > 0 && finalOut > 0 ? (int)Math.Clamp(finalOut * 100L / totalBytes, 1, 100) : 100;
                progress?.Report(new ArchiveProgressInfo
                {
                    ArchiveName = archiveName,
                    ActionText = "done",
                    CurrentFile = archiveName,
                    CurrentFilePercent = 100,
                    OverallPercent = 100,
                    BytesProcessed = totalBytes,
                    TotalBytes = totalBytes,
                    OutputBytes = finalOut,
                    CompressionRatioPercent = finalRatio,
                    Elapsed = sw.Elapsed,
                    EstimatedTimeLeft = TimeSpan.Zero,
                    ProcessedFiles = Math.Max(processedFiles, totalFiles),
                    TotalFiles = totalFiles,
                    IsCompleted = true
                });
            }

            string combined = string.IsNullOrWhiteSpace(errText) ? outLog.ToString().Trim() : $"{outLog}\n{errText}".Trim();
            return new ArchiveOperationResult
            {
                Success = proc.ExitCode == 0,
                OutputPath = options.OutputPath,
                ProcessedFiles = Math.Max(processedFiles, options.InputPaths.Count),
                Message = proc.ExitCode == 0 ? $"Created {archiveName}." : combined
            };
        }
        catch (OperationCanceledException)
        {
            pause?.AttachProcess(null);
            try { if (File.Exists(options.OutputPath)) File.Delete(options.OutputPath); } catch { }
            return new ArchiveOperationResult { Success = false, Message = "Operation canceled." };
        }
    }

    private static List<FileSystemItem> ListWithSevenZip(string sevenZipExe, string archivePath, string? password)
    {
        var args = new List<string> { "l", "-slt", "-ba", "-sccUTF-8" };
        args.Add(string.IsNullOrEmpty(password) ? "-p-" : $"-p{password}");
        args.Add(archivePath);

        var (code, output) = RunProcessAsync(sevenZipExe, args, CancellationToken.None).GetAwaiter().GetResult();
        if (code != 0) throw new InvalidOperationException(output);

        var items = new List<FileSystemItem>();
        FileSystemItem? current = null;

        foreach (string rawLine in output.Split(['\r', '\n']))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line))
            {
                if (current != null && !string.IsNullOrEmpty(current.Name))
                    items.Add(current);
                current = null;
                continue;
            }

            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line[..eq].Trim();
            string val = line[(eq + 1)..].Trim();

            current ??= new FileSystemItem
            {
                FullPath = archivePath,
                IsArchiveEntry = true,
                IconGlyph = "\uE8A5"
            };

            switch (key)
            {
                case "Path":
                    current.ArchiveInnerPath = val;
                    current.Name = val;
                    break;
                case "Folder":
                    current.IsDirectory = val == "+";
                    if (current.IsDirectory)
                    {
                        current.IconGlyph = "\uE8B7";
                        current.TypeDescription = "Folder";
                    }
                    break;
                case "Size":
                    if (long.TryParse(val, out long sz)) current.Size = sz;
                    break;
                case "Packed Size":
                    if (long.TryParse(val, out long psz)) current.PackedSize = psz;
                    break;
                case "Modified":
                    if (DateTime.TryParse(val, out DateTime dt)) current.Modified = dt;
                    break;
                case "Encrypted":
                    current.IsEncrypted = val == "+";
                    break;
            }
        }

        if (current != null && !string.IsNullOrEmpty(current.Name))
            items.Add(current);

        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item.TypeDescription))
            {
                string ext = Path.GetExtension(item.Name).TrimStart('.').ToUpperInvariant();
                item.TypeDescription = string.IsNullOrEmpty(ext) ? "File" : $"{ext} File";
            }
        }
        return items;
    }

    private static List<FileSystemItem> ListWithSharpCompress(string archivePath, string? password)
    {
        var items = new List<FileSystemItem>();
        var opts = new SharpCompress.Readers.ReaderOptions
        {
            Password = password,
            ArchiveEncoding = new ArchiveEncoding { Default = Encoding.UTF8 }
        };
        using var archive = ArchiveFactory.OpenArchive(archivePath, opts);
        foreach (var entry in archive.Entries)
        {
            string key = entry.Key ?? string.Empty;
            items.Add(new FileSystemItem
            {
                Name = key.TrimEnd('/'),
                FullPath = archivePath,
                ArchiveInnerPath = key,
                IsDirectory = entry.IsDirectory,
                IsArchiveEntry = true,
                IsEncrypted = entry.IsEncrypted,
                Size = entry.Size,
                PackedSize = entry.CompressedSize,
                Modified = entry.LastModifiedTime,
                TypeDescription = entry.IsDirectory ? "Folder" : $"{Path.GetExtension(key).TrimStart('.').ToUpperInvariant()} File",
                IconGlyph = entry.IsDirectory ? "\uE8B7" : "\uE8A5"
            });
        }
        return items;
    }

    private static ArchiveOperationResult ExtractWithSharpCompress(string archivePath, string outputDirectory, string? password)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);
            var opts = new SharpCompress.Readers.ReaderOptions
        {
            Password = password,
            ArchiveEncoding = new ArchiveEncoding { Default = Encoding.UTF8 }
        };
            int count = 0;
            using var archive = ArchiveFactory.OpenArchive(archivePath, opts);
            foreach (var entry in archive.Entries.Where(e => !e.IsDirectory))
            {
                entry.WriteToDirectory(outputDirectory, new ExtractionOptions { ExtractFullPath = true, Overwrite = true });
                count++;
            }
            return new ArchiveOperationResult
            {
                Success = true,
                OutputPath = outputDirectory,
                ProcessedFiles = count,
                Message = $"Extracted {count} file(s) to {outputDirectory}."
            };
        }
        catch (Exception ex)
        {
            return new ArchiveOperationResult { Success = false, Message = ex.Message };
        }
    }

    private static ArchiveOperationResult CreateWithManagedFallback(
        CompressOptions options,
        IProgress<ArchiveProgressInfo>? progress = null,
        ArchivePauseController? pause = null,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        string archiveName = Path.GetFileName(options.OutputPath);

        try
        {
            string? outDir = Path.GetDirectoryName(options.OutputPath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

            var entries = new List<(string FullPath, string EntryName, long Length)>();
            long totalBytes = 0;
            foreach (string input in options.InputPaths)
            {
                if (File.Exists(input))
                {
                    long len = new FileInfo(input).Length;
                    entries.Add((input, Path.GetFileName(input), len));
                    totalBytes += len;
                }
                else if (Directory.Exists(input))
                {
                    string root = Path.GetFileName(input.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    foreach (string f in Directory.EnumerateFiles(input, "*", SearchOption.AllDirectories))
                    {
                        long len = new FileInfo(f).Length;
                        string rel = Path.Combine(root, Path.GetRelativePath(input, f)).Replace('\\', '/');
                        entries.Add((f, rel, len));
                        totalBytes += len;
                    }
                }
            }

            if (options.Format == ArchiveFormat.Tar || options.Format == ArchiveFormat.TarGz)
            {
                CompressionType comp = options.Format == ArchiveFormat.TarGz ? CompressionType.GZip : CompressionType.None;
                using var fs = File.Create(options.OutputPath);
                using var writer = WriterFactory.OpenWriter(fs, ArchiveType.Tar, new WriterOptions(comp));
                int count = 0;
                long doneBytes = 0;
                foreach (var (fullPath, entryName, len) in entries)
                {
                    ct.ThrowIfCancellationRequested();
                    pause?.WaitIfPaused(ct);
                    writer.Write(entryName, fullPath);
                    count++;
                    doneBytes += len;
                    double pct = totalBytes > 0 ? Math.Min(100.0, doneBytes * 100.0 / totalBytes) : count * 100.0 / Math.Max(1, entries.Count);
                    int ratio = doneBytes > 0 ? (int)Math.Clamp(fs.Length * 100L / doneBytes, 1, 100) : 100;
                    TimeSpan? eta = pct > 1.0 && pct < 100.0 ? TimeSpan.FromSeconds(sw.Elapsed.TotalSeconds * (100.0 - pct) / pct) : null;
                    progress?.Report(new ArchiveProgressInfo
                    {
                        ArchiveName = archiveName,
                        ActionText = "adding",
                        CurrentFile = entryName,
                        CurrentFilePercent = 100,
                        OverallPercent = pct,
                        BytesProcessed = doneBytes,
                        TotalBytes = totalBytes,
                        OutputBytes = fs.Length,
                        CompressionRatioPercent = ratio,
                        Elapsed = sw.Elapsed,
                        EstimatedTimeLeft = eta,
                        ProcessedFiles = count,
                        TotalFiles = entries.Count
                    });
                }
                progress?.Report(new ArchiveProgressInfo
                {
                    ArchiveName = archiveName,
                    ActionText = "done",
                    CurrentFile = archiveName,
                    CurrentFilePercent = 100,
                    OverallPercent = 100,
                    BytesProcessed = totalBytes,
                    TotalBytes = totalBytes,
                    OutputBytes = fs.Length,
                    CompressionRatioPercent = totalBytes > 0 ? (int)Math.Clamp(fs.Length * 100L / totalBytes, 1, 100) : 100,
                    Elapsed = sw.Elapsed,
                    EstimatedTimeLeft = TimeSpan.Zero,
                    ProcessedFiles = count,
                    TotalFiles = entries.Count,
                    IsCompleted = true
                });
                return new ArchiveOperationResult { Success = true, OutputPath = options.OutputPath, ProcessedFiles = count, Message = $"Created {archiveName}." };
            }

            // Default ZIP fallback with chunked progress streaming
            CompressionLevel zipLevel = options.Level switch
            {
                CompressionLevelOption.Store => CompressionLevel.NoCompression,
                CompressionLevelOption.Fast => CompressionLevel.Fastest,
                CompressionLevelOption.Maximum or CompressionLevelOption.Ultra => CompressionLevel.SmallestSize,
                _ => CompressionLevel.Optimal
            };

            byte[] buffer = new byte[128 * 1024];
            int files = 0;
            long bytesProcessed = 0;
            using (var fs = File.Create(options.OutputPath))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false))
            {
                foreach (var (fullPath, entryName, fileLen) in entries)
                {
                    ct.ThrowIfCancellationRequested();
                    pause?.WaitIfPaused(ct);
                    var entry = zip.CreateEntry(entryName, zipLevel);
                    long fileDone = 0;
                    using (var src = File.OpenRead(fullPath))
                    using (var dst = entry.Open())
                    {
                        int read;
                        while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            ct.ThrowIfCancellationRequested();
                            pause?.WaitIfPaused(ct);
                            dst.Write(buffer, 0, read);
                            fileDone += read;
                            bytesProcessed += read;

                            double filePct = fileLen > 0 ? Math.Min(100.0, fileDone * 100.0 / fileLen) : 100.0;
                            double overallPct = totalBytes > 0 ? Math.Min(100.0, bytesProcessed * 100.0 / totalBytes) : (files + 1) * 100.0 / Math.Max(1, entries.Count);
                            int ratio = bytesProcessed > 0 ? (int)Math.Clamp(fs.Length * 100L / bytesProcessed, 1, 100) : 100;
                            TimeSpan? eta = overallPct > 1.0 && overallPct < 100.0 ? TimeSpan.FromSeconds(sw.Elapsed.TotalSeconds * (100.0 - overallPct) / overallPct) : null;

                            progress?.Report(new ArchiveProgressInfo
                            {
                                ArchiveName = archiveName,
                                ActionText = "adding",
                                CurrentFile = entryName,
                                CurrentFilePercent = filePct,
                                OverallPercent = overallPct,
                                BytesProcessed = bytesProcessed,
                                TotalBytes = totalBytes,
                                OutputBytes = fs.Length,
                                CompressionRatioPercent = ratio,
                                Elapsed = sw.Elapsed,
                                EstimatedTimeLeft = eta,
                                ProcessedFiles = files,
                                TotalFiles = entries.Count
                            });
                        }
                    }
                    files++;
                }
            }

            long outLen = File.Exists(options.OutputPath) ? new FileInfo(options.OutputPath).Length : 0;
            progress?.Report(new ArchiveProgressInfo
            {
                ArchiveName = archiveName,
                ActionText = "done",
                CurrentFile = archiveName,
                CurrentFilePercent = 100,
                OverallPercent = 100,
                BytesProcessed = totalBytes,
                TotalBytes = totalBytes,
                OutputBytes = outLen,
                CompressionRatioPercent = totalBytes > 0 && outLen > 0 ? (int)Math.Clamp(outLen * 100L / totalBytes, 1, 100) : 100,
                Elapsed = sw.Elapsed,
                EstimatedTimeLeft = TimeSpan.Zero,
                ProcessedFiles = files,
                TotalFiles = entries.Count,
                IsCompleted = true
            });

            return new ArchiveOperationResult { Success = true, OutputPath = options.OutputPath, ProcessedFiles = files, Message = $"Created {archiveName}." };
        }
        catch (OperationCanceledException)
        {
            try { if (File.Exists(options.OutputPath)) File.Delete(options.OutputPath); } catch { }
            return new ArchiveOperationResult { Success = false, Message = "Operation canceled." };
        }
        catch (Exception ex)
        {
            return new ArchiveOperationResult { Success = false, Message = ex.Message };
        }
    }

    private static async Task<(int ExitCode, string Output)> RunProcessAsync(string exePath, IEnumerable<string> args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (string arg in args) psi.ArgumentList.Add(arg);

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {exePath}");
        try { proc.StandardInput.Close(); } catch { }
        using var reg = ct.Register(() =>
        {
            try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
        });
        Task<string> stdOut = proc.StandardOutput.ReadToEndAsync(ct);
        Task<string> stdErr = proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);
        string outText = await stdOut;
        string errText = await stdErr;
        return (proc.ExitCode, string.IsNullOrWhiteSpace(errText) ? outText : $"{outText}\n{errText}".Trim());
    }
}
