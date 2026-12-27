using System.Diagnostics;
using System.Runtime.InteropServices;

namespace UniZip.Core.Models;

public enum ArchiveFormat
{
    SevenZip,
    Zip,
    Tar,
    TarGz,
    Uzp,
    SfxExe
}

public enum CompressionLevelOption
{
    Store = 0,
    Fast = 3,
    Normal = 5,
    Maximum = 7,
    Ultra = 9
}

public sealed class FileSystemItem
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public string ArchiveInnerPath { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public bool IsDrive { get; set; }
    public bool IsArchive { get; set; }
    public bool IsArchiveEntry { get; set; }
    public bool IsEncrypted { get; set; }
    public long Size { get; set; }
    public long PackedSize { get; set; }
    public DateTime? Modified { get; set; }
    public string TypeDescription { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = "\uE8A5";

    public string SizeDisplay => IsDirectory && Size == 0 ? string.Empty : FormatBytes(Size);
    public string PackedSizeDisplay => PackedSize <= 0 ? string.Empty : FormatBytes(PackedSize);
    public string ModifiedDisplay => Modified.HasValue ? Modified.Value.ToString("yyyy-MM-dd HH:mm") : string.Empty;

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0) return string.Empty;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return unit == 0 ? $"{bytes:N0} B" : $"{value:N1} {units[unit]}";
    }
}

public sealed class CompressOptions
{
    public List<string> InputPaths { get; set; } = [];
    public string OutputPath { get; set; } = string.Empty;
    public ArchiveFormat Format { get; set; } = ArchiveFormat.SevenZip;
    public CompressionLevelOption Level { get; set; } = CompressionLevelOption.Normal;
    public string? Password { get; set; }
    public bool EncryptFileNames { get; set; }
    public bool CreateSfx { get; set; }
    public int DictionarySizeMb { get; set; }
    public string? SplitVolumeSize { get; set; }
    public bool CreateSolid { get; set; }
    public bool DeleteFilesAfterArchiving { get; set; }
    public bool TestAfterArchiving { get; set; }
}

public sealed class ArchiveProgressInfo
{
    public string ArchiveName { get; set; } = string.Empty;
    public string ActionText { get; set; } = "adding";
    public string CurrentFile { get; set; } = string.Empty;
    public double CurrentFilePercent { get; set; }
    public double OverallPercent { get; set; }
    public long BytesProcessed { get; set; }
    public long TotalBytes { get; set; }
    public long OutputBytes { get; set; }
    public int CompressionRatioPercent { get; set; }
    public TimeSpan Elapsed { get; set; }
    public TimeSpan? EstimatedTimeLeft { get; set; }
    public int ProcessedFiles { get; set; }
    public int TotalFiles { get; set; }
    public bool IsCompleted { get; set; }
    public bool IsPaused { get; set; }
}

public sealed class ArchivePauseController : IDisposable
{
    private readonly ManualResetEventSlim _gate = new(true);
    private readonly object _procLock = new();
    private Process? _activeProcess;
    private volatile bool _isPaused;
    private volatile bool _isBackground;

    public bool IsPaused => _isPaused;
    public bool IsBackground => _isBackground;

    [DllImport("ntdll.dll")]
    private static extern int NtSuspendProcess(nint processHandle);

    [DllImport("ntdll.dll")]
    private static extern int NtResumeProcess(nint processHandle);

    public void AttachProcess(Process? process)
    {
        lock (_procLock)
        {
            _activeProcess = process;
            if (process != null && !process.HasExited)
            {
                if (_isBackground)
                {
                    try { process.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                }
                if (_isPaused)
                {
                    try { NtSuspendProcess(process.Handle); } catch { }
                }
            }
        }
    }

    public void Pause()
    {
        if (_isPaused) return;
        _isPaused = true;
        _gate.Reset();
        lock (_procLock)
        {
            if (_activeProcess != null && !_activeProcess.HasExited)
            {
                try { NtSuspendProcess(_activeProcess.Handle); } catch { }
            }
        }
    }

    public void Resume()
    {
        if (!_isPaused) return;
        _isPaused = false;
        _gate.Set();
        lock (_procLock)
        {
            if (_activeProcess != null && !_activeProcess.HasExited)
            {
                try { NtResumeProcess(_activeProcess.Handle); } catch { }
            }
        }
    }

    public void SetBackgroundPriority(bool enabled)
    {
        _isBackground = enabled;
        lock (_procLock)
        {
            if (_activeProcess != null && !_activeProcess.HasExited)
            {
                try { _activeProcess.PriorityClass = enabled ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Normal; } catch { }
            }
        }
    }

    public void WaitIfPaused(CancellationToken ct)
    {
        if (_isPaused)
            _gate.Wait(ct);
    }

    public void Dispose()
    {
        Resume();
        _gate.Dispose();
    }
}

public sealed class ArchiveOperationResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string OutputPath { get; set; } = string.Empty;
    public int ProcessedFiles { get; set; }
}
