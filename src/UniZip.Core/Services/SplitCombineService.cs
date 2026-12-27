using UniZip.Core.Models;

namespace UniZip.Core.Services;

public static class SplitCombineService
{
    public static async Task<ArchiveOperationResult> SplitFileAsync(
        string inputFile,
        string outputDirectory,
        long volumeSizeBytes,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (!File.Exists(inputFile))
            return new ArchiveOperationResult { Success = false, Message = "Input file not found." };
        if (volumeSizeBytes < 1024)
            return new ArchiveOperationResult { Success = false, Message = "Volume size must be at least 1 KB." };

        return await Task.Run(() =>
        {
            Directory.CreateDirectory(outputDirectory);
            string baseName = Path.GetFileName(inputFile);
            long totalLength = new FileInfo(inputFile).Length;
            long totalRead = 0;
            int partIndex = 1;

            using var src = new FileStream(inputFile, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256);
            byte[] buffer = new byte[1024 * 256];

            while (totalRead < totalLength || partIndex == 1)
            {
                ct.ThrowIfCancellationRequested();
                string partPath = Path.Combine(outputDirectory, $"{baseName}.{partIndex:D3}");
                long writtenForPart = 0;

                using (var dst = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256))
                {
                    while (writtenForPart < volumeSizeBytes)
                    {
                        ct.ThrowIfCancellationRequested();
                        int toRead = (int)Math.Min(buffer.Length, volumeSizeBytes - writtenForPart);
                        int read = src.Read(buffer, 0, toRead);
                        if (read <= 0) break;
                        dst.Write(buffer, 0, read);
                        writtenForPart += read;
                        totalRead += read;
                        if (totalLength > 0)
                            progress?.Report((double)totalRead / totalLength * 100.0);
                    }
                }

                if (totalRead >= totalLength) break;
                partIndex++;
            }

            return new ArchiveOperationResult
            {
                Success = true,
                OutputPath = outputDirectory,
                ProcessedFiles = partIndex,
                Message = $"Split {baseName} into {partIndex} volume(s)."
            };
        }, ct);
    }

    public static async Task<ArchiveOperationResult> CombineFilesAsync(
        string firstVolumePath,
        string outputFilePath,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (!File.Exists(firstVolumePath))
            return new ArchiveOperationResult { Success = false, Message = "First volume (.001) not found." };

        return await Task.Run(() =>
        {
            string dir = Path.GetDirectoryName(firstVolumePath) ?? string.Empty;
            string name = Path.GetFileName(firstVolumePath);
            int dot = name.LastIndexOf('.');
            string prefix = dot > 0 ? name[..dot] : name;

            var parts = new List<string>();
            for (int i = 1; i <= 9999; i++)
            {
                string candidate = Path.Combine(dir, $"{prefix}.{i:D3}");
                if (!File.Exists(candidate)) break;
                parts.Add(candidate);
            }

            if (parts.Count == 0)
                return new ArchiveOperationResult { Success = false, Message = "No sequential .001/.002 volumes found." };

            long totalBytes = parts.Sum(p => new FileInfo(p).Length);
            long copied = 0;
            string? outDir = Path.GetDirectoryName(outputFilePath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

            using var dst = new FileStream(outputFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 256);
            byte[] buffer = new byte[1024 * 256];

            foreach (string part in parts)
            {
                using var src = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 256);
                int read;
                while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    dst.Write(buffer, 0, read);
                    copied += read;
                    if (totalBytes > 0)
                        progress?.Report((double)copied / totalBytes * 100.0);
                }
            }

            return new ArchiveOperationResult
            {
                Success = true,
                OutputPath = outputFilePath,
                ProcessedFiles = parts.Count,
                Message = $"Combined {parts.Count} volume(s) into {Path.GetFileName(outputFilePath)}."
            };
        }, ct);
    }
}
