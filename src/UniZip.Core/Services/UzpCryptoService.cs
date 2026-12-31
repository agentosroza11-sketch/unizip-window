using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UniZip.Core.Models;

namespace UniZip.Core.Services;

/// <summary>
/// Custom .uzp encrypted archive format (UZP1):
/// [Magic "UZP1"(4)] [Salt(16)] [Nonce(12)] [Tag(16)] [Ciphertext(ZIP payload)]
/// Encrypted with AES-256-GCM using PBKDF2-SHA256 (100,000 iterations).
/// </summary>
public static class UzpCryptoService
{
    private static readonly byte[] Magic = "UZP1"u8.ToArray();
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int HeaderSize = 4 + SaltSize + NonceSize + TagSize;

    public static bool IsUzpFile(string path)
    {
        if (!File.Exists(path)) return false;
        try
        {
            using var fs = File.OpenRead(path);
            if (fs.Length < HeaderSize) return false;
            byte[] header = new byte[4];
            return fs.Read(header, 0, 4) == 4 && header.AsSpan().SequenceEqual(Magic);
        }
        catch
        {
            return false;
        }
    }

    public static ArchiveOperationResult CreateUzpArchive(
        IReadOnlyList<string> inputPaths,
        string outputUzpPath,
        string password,
        CompressionLevelOption level = CompressionLevelOption.Normal,
        IProgress<ArchiveProgressInfo>? progress = null,
        ArchivePauseController? pause = null,
        CancellationToken ct = default)
    {
        if (inputPaths.Count == 0)
            return new ArchiveOperationResult { Success = false, Message = "No input files selected." };
        if (string.IsNullOrWhiteSpace(password))
            return new ArchiveOperationResult { Success = false, Message = "Password is required for .uzp encryption." };

        var sw = Stopwatch.StartNew();
        string archiveName = Path.GetFileName(outputUzpPath);
        var entries = new List<(string FullPath, string EntryName, long Length)>();
        long totalBytes = 0;

        foreach (string input in inputPaths)
        {
            if (File.Exists(input))
            {
                long len = new FileInfo(input).Length;
                entries.Add((input, Path.GetFileName(input), len));
                totalBytes += len;
            }
            else if (Directory.Exists(input))
            {
                string rootName = Path.GetFileName(input.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                foreach (string file in Directory.EnumerateFiles(input, "*", SearchOption.AllDirectories))
                {
                    long len = new FileInfo(file).Length;
                    string rel = Path.GetRelativePath(input, file);
                    string entryName = Path.Combine(rootName, rel).Replace('\\', '/');
                    entries.Add((file, entryName, len));
                    totalBytes += len;
                }
            }
        }

        int count = 0;
        long bytesProcessed = 0;
        byte[] zipBytes;
        byte[] buffer = new byte[128 * 1024];

        try
        {
            using (var ms = new MemoryStream())
            {
                CompressionLevel zipLevel = level switch
                {
                    CompressionLevelOption.Store => CompressionLevel.NoCompression,
                    CompressionLevelOption.Fast => CompressionLevel.Fastest,
                    CompressionLevelOption.Maximum or CompressionLevelOption.Ultra => CompressionLevel.SmallestSize,
                    _ => CompressionLevel.Optimal
                };

                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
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
                                double overallPct = totalBytes > 0 ? Math.Min(90.0, bytesProcessed * 90.0 / totalBytes) : Math.Min(90.0, (count + 1) * 90.0 / Math.Max(1, entries.Count));
                                int ratio = bytesProcessed > 0 ? (int)Math.Clamp(ms.Length * 100L / bytesProcessed, 1, 100) : 100;
                                TimeSpan? eta = overallPct > 1.0 ? TimeSpan.FromSeconds(sw.Elapsed.TotalSeconds * (100.0 - overallPct) / overallPct) : null;

                                progress?.Report(new ArchiveProgressInfo
                                {
                                    ArchiveName = archiveName,
                                    ActionText = "adding",
                                    CurrentFile = entryName,
                                    CurrentFilePercent = filePct,
                                    OverallPercent = overallPct,
                                    BytesProcessed = bytesProcessed,
                                    TotalBytes = totalBytes,
                                    OutputBytes = ms.Length,
                                    CompressionRatioPercent = ratio,
                                    Elapsed = sw.Elapsed,
                                    EstimatedTimeLeft = eta,
                                    ProcessedFiles = count,
                                    TotalFiles = entries.Count
                                });
                            }
                        }
                        count++;
                    }
                }
                zipBytes = ms.ToArray();
            }

            ct.ThrowIfCancellationRequested();
            pause?.WaitIfPaused(ct);

            int finalRatio = totalBytes > 0 ? (int)Math.Clamp(zipBytes.Length * 100L / totalBytes, 1, 100) : 100;
            progress?.Report(new ArchiveProgressInfo
            {
                ArchiveName = archiveName,
                ActionText = "encrypting (AES-256-GCM)",
                CurrentFile = archiveName,
                CurrentFilePercent = 50,
                OverallPercent = 94,
                BytesProcessed = totalBytes,
                TotalBytes = totalBytes,
                OutputBytes = zipBytes.Length,
                CompressionRatioPercent = finalRatio,
                Elapsed = sw.Elapsed,
                EstimatedTimeLeft = TimeSpan.FromSeconds(1),
                ProcessedFiles = count,
                TotalFiles = entries.Count
            });

            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
            byte[] key = DeriveKey(password, salt);
            byte[] ciphertext = new byte[zipBytes.Length];
            byte[] tag = new byte[TagSize];

            using (var aes = new AesGcm(key, TagSize))
            {
                aes.Encrypt(nonce, zipBytes, ciphertext, tag, Magic);
            }

            ct.ThrowIfCancellationRequested();
            string? outDir = Path.GetDirectoryName(outputUzpPath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

            using (var fs = File.Create(outputUzpPath))
            {
                fs.Write(Magic);
                fs.Write(salt);
                fs.Write(nonce);
                fs.Write(tag);
                fs.Write(ciphertext);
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
                OutputBytes = HeaderSize + ciphertext.LongLength,
                CompressionRatioPercent = finalRatio,
                Elapsed = sw.Elapsed,
                EstimatedTimeLeft = TimeSpan.Zero,
                ProcessedFiles = count,
                TotalFiles = entries.Count,
                IsCompleted = true
            });

            return new ArchiveOperationResult
            {
                Success = true,
                OutputPath = outputUzpPath,
                ProcessedFiles = count,
                Message = $"Encrypted {count} file(s) into {archiveName}."
            };
        }
        catch (OperationCanceledException)
        {
            try { if (File.Exists(outputUzpPath)) File.Delete(outputUzpPath); } catch { }
            return new ArchiveOperationResult { Success = false, Message = "Operation canceled." };
        }
    }

    public static List<FileSystemItem> ListUzpEntries(string uzpPath, string password)
    {
        byte[] zipBytes = DecryptPayload(uzpPath, password);
        var items = new List<FileSystemItem>();
        using var ms = new MemoryStream(zipBytes);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            bool isDir = entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');
            items.Add(new FileSystemItem
            {
                Name = entry.FullName.TrimEnd('/'),
                FullPath = uzpPath,
                ArchiveInnerPath = entry.FullName,
                IsDirectory = isDir,
                IsArchiveEntry = true,
                IsEncrypted = true,
                Size = entry.Length,
                PackedSize = entry.CompressedLength,
                Modified = entry.LastWriteTime.DateTime,
                TypeDescription = isDir ? "Folder" : "UZP Encrypted File",
                IconGlyph = isDir ? "\uE8B7" : "\uE72E"
            });
        }
        return items;
    }

    public static ArchiveOperationResult ExtractUzpArchive(
        string uzpPath,
        string outputDirectory,
        string password,
        IProgress<ArchiveProgressInfo>? progress = null,
        ArchivePauseController? pause = null,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        string archiveName = Path.GetFileName(uzpPath);
        try
        {
            progress?.Report(new ArchiveProgressInfo
            {
                ArchiveName = archiveName,
                ActionText = "decrypting",
                CurrentFile = archiveName,
                OverallPercent = 2,
                Elapsed = sw.Elapsed
            });

            byte[] zipBytes = DecryptPayload(uzpPath, password);
            Directory.CreateDirectory(outputDirectory);

            int count = 0;
            using var ms = new MemoryStream(zipBytes);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            string fullOutDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDirectory));
            string fullOutDirWithSep = fullOutDir + Path.DirectorySeparatorChar;
            long totalBytes = zip.Entries.Sum(e => e.Length);
            int totalFiles = zip.Entries.Count(e => !(e.FullName.EndsWith('/') || e.FullName.EndsWith('\\')));
            long done = 0;
            byte[] buffer = new byte[128 * 1024];

            foreach (var entry in zip.Entries)
            {
                ct.ThrowIfCancellationRequested();
                pause?.WaitIfPaused(ct);

                string destPath = Path.GetFullPath(Path.Combine(fullOutDir, entry.FullName));
                if (!destPath.StartsWith(fullOutDirWithSep, StringComparison.OrdinalIgnoreCase) &&
                    !destPath.Equals(fullOutDir, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                {
                    Directory.CreateDirectory(destPath);
                    continue;
                }

                string? parent = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

                long fileDone = 0;
                using (var src = entry.Open())
                using (var dst = File.Create(destPath))
                {
                    int read;
                    while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        ct.ThrowIfCancellationRequested();
                        pause?.WaitIfPaused(ct);
                        dst.Write(buffer, 0, read);
                        fileDone += read;
                        done += read;

                        double filePct = entry.Length > 0 ? Math.Min(100.0, fileDone * 100.0 / entry.Length) : 100.0;
                        double overall = totalBytes > 0 ? Math.Min(100.0, 5 + done * 95.0 / totalBytes) : 50;
                        progress?.Report(new ArchiveProgressInfo
                        {
                            ArchiveName = archiveName,
                            ActionText = "extracting",
                            CurrentFile = entry.FullName,
                            CurrentFilePercent = filePct,
                            OverallPercent = overall,
                            BytesProcessed = done,
                            TotalBytes = totalBytes,
                            OutputBytes = done,
                            CompressionRatioPercent = 100,
                            Elapsed = sw.Elapsed,
                            EstimatedTimeLeft = overall > 6 && overall < 100 ? TimeSpan.FromSeconds(sw.Elapsed.TotalSeconds * (100 - overall) / overall) : null,
                            ProcessedFiles = count,
                            TotalFiles = totalFiles
                        });
                    }
                }
                try { File.SetLastWriteTime(destPath, entry.LastWriteTime.DateTime); } catch { }
                count++;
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
                CompressionRatioPercent = 100,
                Elapsed = sw.Elapsed,
                EstimatedTimeLeft = TimeSpan.Zero,
                ProcessedFiles = count,
                TotalFiles = totalFiles,
                IsCompleted = true
            });

            return new ArchiveOperationResult
            {
                Success = true,
                OutputPath = outputDirectory,
                ProcessedFiles = count,
                Message = $"Decrypted and extracted {count} file(s)."
            };
        }
        catch (OperationCanceledException)
        {
            return new ArchiveOperationResult { Success = false, Message = "Operation canceled." };
        }
        catch (CryptographicException)
        {
            return new ArchiveOperationResult { Success = false, Message = "Invalid password or corrupted .uzp archive." };
        }
        catch (Exception ex)
        {
            return new ArchiveOperationResult { Success = false, Message = ex.Message };
        }
    }

    public static bool TestUzpArchive(string uzpPath, string password, out string message)
    {
        try
        {
            byte[] zipBytes = DecryptPayload(uzpPath, password);
            using var ms = new MemoryStream(zipBytes);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
            message = $"OK — Verified {zip.Entries.Count} encrypted entry(ies) with AES-256-GCM.";
            return true;
        }
        catch (CryptographicException)
        {
            message = "Authentication failed: wrong password or tampered .uzp file.";
            return false;
        }
        catch (Exception ex)
        {
            message = ex.Message;
            return false;
        }
    }

    private static byte[] DecryptPayload(string uzpPath, string password)
    {
        byte[] all = File.ReadAllBytes(uzpPath);
        if (all.Length < HeaderSize || !all.AsSpan(0, 4).SequenceEqual(Magic))
            throw new InvalidDataException("Not a valid .uzp archive.");

        byte[] salt = all[4..(4 + SaltSize)];
        byte[] nonce = all[(4 + SaltSize)..(4 + SaltSize + NonceSize)];
        byte[] tag = all[(4 + SaltSize + NonceSize)..HeaderSize];
        byte[] ciphertext = all[HeaderSize..];

        byte[] key = DeriveKey(password, salt);
        byte[] plaintext = new byte[ciphertext.Length];

        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Decrypt(nonce, ciphertext, tag, plaintext, Magic);
        }
        return plaintext;
    }

    private static byte[] DeriveKey(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, 100_000, HashAlgorithmName.SHA256, 32);
}
