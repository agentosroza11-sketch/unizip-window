using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using UniZip.Core.Models;

namespace UniZip.Core.Services;

/// <summary>
/// Universal-File-Encryptor compatible packager &amp; decryptor.
/// Appends an authenticated AES-256-GCM encrypted payload + JSON header + footer to UniZip.EncryptorStub.exe.
/// Footer layout: [PayloadBytes] [HeaderJsonBytes] [HeaderLen(4)] [PayloadLen(8)] [Magic "UNIZIP_UFE_V1\0"(14)]
/// </summary>
public static class UniversalEncryptorService
{
    private static readonly byte[] FooterMagic = Encoding.ASCII.GetBytes("UNIZIP_UFE_V1\0"); // 14 bytes
    private const int FooterMetaSize = 4 + 8 + 14; // 26 bytes
    private const int TagSize = 16;
    private const int NonceSize = 12;

    public static string? FindStubExecutable()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Assets", "Stubs", "UniZip.EncryptorStub.exe"),
            Path.Combine(baseDir, "UniZip.EncryptorStub.exe"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "UniZip.EncryptorStub", "bin", "x64", "Debug", "net10.0-windows10.0.19041.0", "UniZip.EncryptorStub.exe")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "UniZip.EncryptorStub", "bin", "x64", "Release", "net10.0-windows10.0.19041.0", "UniZip.EncryptorStub.exe"))
        ];

        return candidates.FirstOrDefault(File.Exists);
    }

    public static string? FindDefaultIconPath()
    {
        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, "Assets", "UniZip.ico"),
            Path.Combine(baseDir, "UniZip.ico"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "UniZip.App", "Assets", "UniZip.ico"))
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    public static ArchiveOperationResult CreateEncryptedExe(
        UniversalEncryptOptions options,
        string? stubExePath = null,
        IProgress<ArchiveProgressInfo>? progress = null,
        ArchivePauseController? pause = null,
        CancellationToken ct = default)
    {
        if (options.InputFiles.Count == 0)
            return new ArchiveOperationResult { Success = false, Message = "Please choose at least one file to encrypt." };

        if (options.Mode != EncryptionMode.FileToExeNoPassword && string.IsNullOrWhiteSpace(options.EncryptionKey))
            return new ArchiveOperationResult { Success = false, Message = "Please specify an Encryption Key." };

        string? stub = stubExePath ?? FindStubExecutable();
        if (string.IsNullOrEmpty(stub) || !File.Exists(stub))
            return new ArchiveOperationResult { Success = false, Message = "UniZip.EncryptorStub.exe was not found. Please build UniZip.EncryptorStub first." };

        var sw = Stopwatch.StartNew();
        string archiveName = Path.GetFileName(options.OutputExePath);

        try
        {
            // Optional backup original files as *.bak
            if (options.BackupOriginalAsBak)
            {
                foreach (string input in options.InputFiles)
                {
                    ct.ThrowIfCancellationRequested();
                    if (File.Exists(input))
                    {
                        string bakPath = input + ".bak";
                        if (!File.Exists(bakPath))
                            File.Copy(input, bakPath, overwrite: false);
                    }
                }
            }

            // Collect all input files/folders up front for accurate progress
            var entries = new List<(string FullPath, string EntryName, long Length)>();
            long totalBytes = 0;
            foreach (string input in options.InputFiles)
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

            // Pack all input files/folders into an in-memory ZIP stream with live progress
            var fileMeta = new List<UfeFileMetadata>();
            byte[] plainZip;
            long bytesProcessed = 0;
            byte[] buffer = new byte[128 * 1024];

            using (var ms = new MemoryStream())
            {
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
                {
                    int idx = 0;
                    foreach (var (fullPath, entryName, fileLen) in entries)
                    {
                        ct.ThrowIfCancellationRequested();
                        pause?.WaitIfPaused(ct);

                        var entry = zip.CreateEntry(entryName, CompressionLevel.NoCompression);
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
                                double overallPct = totalBytes > 0 ? Math.Min(80.0, bytesProcessed * 80.0 / totalBytes) : Math.Min(80.0, (idx + 1) * 80.0 / Math.Max(1, entries.Count));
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
                                    CompressionRatioPercent = 100,
                                    Elapsed = sw.Elapsed,
                                    EstimatedTimeLeft = eta,
                                    ProcessedFiles = idx,
                                    TotalFiles = entries.Count
                                });
                            }
                        }
                        fileMeta.Add(new UfeFileMetadata { RelativePath = entryName, OriginalSize = fileLen });
                        idx++;
                    }
                }
                plainZip = ms.ToArray();
            }

            ct.ThrowIfCancellationRequested();
            pause?.WaitIfPaused(ct);

            progress?.Report(new ArchiveProgressInfo
            {
                ArchiveName = archiveName,
                ActionText = "encrypting EXE (AES-256-GCM)",
                CurrentFile = archiveName,
                CurrentFilePercent = 50,
                OverallPercent = 88,
                BytesProcessed = totalBytes,
                TotalBytes = totalBytes,
                OutputBytes = plainZip.LongLength,
                CompressionRatioPercent = 100,
                Elapsed = sw.Elapsed,
                EstimatedTimeLeft = TimeSpan.FromSeconds(1),
                ProcessedFiles = fileMeta.Count,
                TotalFiles = entries.Count
            });

            // Encrypt payload with random 256-bit CEK
            byte[] cek = RandomNumberGenerator.GetBytes(32);
            byte[] payloadNonce = RandomNumberGenerator.GetBytes(NonceSize);
            byte[] payloadTag = new byte[TagSize];
            byte[] encryptedPayload = new byte[plainZip.Length];

            using (var aes = new AesGcm(cek, TagSize))
            {
                aes.Encrypt(payloadNonce, plainZip, encryptedPayload, payloadTag, FooterMagic);
            }

            var header = new UfePackageHeader
            {
                Version = 1,
                PackageId = Guid.NewGuid().ToString("N"),
                Mode = options.Mode,
                BindingFlags = options.Mode == EncryptionMode.NonPcBinding || options.Mode == EncryptionMode.FileToExeNoPassword
                    ? HardwareBindingFlags.None
                    : options.BindingFlags,
                ProductId = options.ProductId?.Trim() ?? string.Empty,
                DialogTitle = string.IsNullOrWhiteSpace(options.DialogTitle) ? "UniZip Protected Package" : options.DialogTitle,
                DialogHint = options.DialogHint ?? string.Empty,
                PayloadNonceBase64 = Convert.ToBase64String(payloadNonce),
                PayloadTagBase64 = Convert.ToBase64String(payloadTag),
                Files = fileMeta,
                CreatedUtc = DateTime.UtcNow
            };

            if (options.Mode == EncryptionMode.FileToExeNoPassword)
            {
                header.PlainCekBase64 = Convert.ToBase64String(cek);
            }
            else
            {
                byte[] masterKey = UnlockPasswordService.DeriveMasterKey(options.EncryptionKey);
                byte[] masterKeyHash = UnlockPasswordService.ComputeMasterKeyHash(masterKey);
                byte[] wrapNonce = RandomNumberGenerator.GetBytes(NonceSize);
                byte[] wrapTag = new byte[TagSize];
                byte[] wrappedCek = new byte[cek.Length];

                using (var wrapAes = new AesGcm(masterKey, TagSize))
                {
                    wrapAes.Encrypt(wrapNonce, cek, wrappedCek, wrapTag);
                }

                header.MasterKeyHashBase64 = Convert.ToBase64String(masterKeyHash);
                header.WrappedCekBase64 = Convert.ToBase64String(wrappedCek);
                header.WrapNonceBase64 = Convert.ToBase64String(wrapNonce);
                header.WrapTagBase64 = Convert.ToBase64String(wrapTag);
            }

            byte[] headerJson = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(header));

            ct.ThrowIfCancellationRequested();
            string? outDir = Path.GetDirectoryName(options.OutputExePath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

            File.Copy(stub, options.OutputExePath, overwrite: true);

            // NOTE: Do NOT run Win32 BeginUpdateResource/EndUpdateResource on a .NET PublishSingleFile
            // executable, because EndUpdateResource strips/shifts the .NET single-file bundle overlay
            // and causes the apphost to fail with "You must install .NET Desktop Runtime".
            // UniZip.EncryptorStub.exe already embeds UniZip.ico at compile time.

            // Append encrypted payload + header + magic footer
            using (var fs = new FileStream(options.OutputExePath, FileMode.Append, FileAccess.Write))
            {
                fs.Write(encryptedPayload);
                fs.Write(headerJson);

                byte[] footer = new byte[FooterMetaSize];
                BinaryPrimitives.WriteInt32LittleEndian(footer.AsSpan(0, 4), headerJson.Length);
                BinaryPrimitives.WriteInt64LittleEndian(footer.AsSpan(4, 8), encryptedPayload.LongLength);
                Buffer.BlockCopy(FooterMagic, 0, footer, 12, FooterMagic.Length);
                fs.Write(footer);
            }

            long finalLen = new FileInfo(options.OutputExePath).Length;
            progress?.Report(new ArchiveProgressInfo
            {
                ArchiveName = archiveName,
                ActionText = "done",
                CurrentFile = archiveName,
                CurrentFilePercent = 100,
                OverallPercent = 100,
                BytesProcessed = totalBytes,
                TotalBytes = totalBytes,
                OutputBytes = finalLen,
                CompressionRatioPercent = 100,
                Elapsed = sw.Elapsed,
                EstimatedTimeLeft = TimeSpan.Zero,
                ProcessedFiles = fileMeta.Count,
                TotalFiles = entries.Count,
                IsCompleted = true
            });

            return new ArchiveOperationResult
            {
                Success = true,
                OutputPath = options.OutputExePath,
                ProcessedFiles = fileMeta.Count,
                Message = $"Created encrypted EXE ({fileMeta.Count} file(s)): {archiveName}"
            };
        }
        catch (OperationCanceledException)
        {
            try { if (File.Exists(options.OutputExePath)) File.Delete(options.OutputExePath); } catch { }
            return new ArchiveOperationResult { Success = false, Message = "Operation canceled." };
        }
    }

    public static bool TryReadHeader(string exePath, out UfePackageHeader? header, out long payloadOffset, out long payloadLength)
    {
        header = null;
        payloadOffset = 0;
        payloadLength = 0;

        if (!File.Exists(exePath)) return false;

        try
        {
            using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (fs.Length < FooterMetaSize) return false;

            fs.Seek(-FooterMetaSize, SeekOrigin.End);
            byte[] footer = new byte[FooterMetaSize];
            fs.ReadExactly(footer);

            if (!footer.AsSpan(12, FooterMagic.Length).SequenceEqual(FooterMagic))
                return false;

            int headerLen = BinaryPrimitives.ReadInt32LittleEndian(footer.AsSpan(0, 4));
            payloadLength = BinaryPrimitives.ReadInt64LittleEndian(footer.AsSpan(4, 8));

            long totalTail = payloadLength + headerLen + FooterMetaSize;
            if (headerLen <= 0 || payloadLength < 0 || totalTail > fs.Length)
                return false;

            payloadOffset = fs.Length - totalTail;
            fs.Seek(payloadOffset + payloadLength, SeekOrigin.Begin);
            byte[] headerBytes = new byte[headerLen];
            fs.ReadExactly(headerBytes);

            header = JsonSerializer.Deserialize<UfePackageHeader>(headerBytes);
            return header != null;
        }
        catch
        {
            return false;
        }
    }

    public static string GetExpectedUnlockId(UfePackageHeader header, string? overrideUnlockId = null)
    {
        if (!string.IsNullOrWhiteSpace(overrideUnlockId))
            return HardwareIdService.NormalizeMachineId(overrideUnlockId);

        return header.Mode switch
        {
            EncryptionMode.NonPcBinding or EncryptionMode.FileToExeNoPassword => HardwareIdService.NonPcBindingMachineId,
            EncryptionMode.OneTimeSameKeyProductId => HardwareIdService.GetFileUnlockId(header.BindingFlags, header.ProductId),
            _ => HardwareIdService.GetFileUnlockId(header.BindingFlags, header.PackageId)
        };
    }

    public static ArchiveOperationResult DecryptAndExtractExe(
        string exePath,
        string outputDirectory,
        string? openPassword,
        string? overrideMachineId = null,
        DateTime? utcNow = null)
    {
        if (!TryReadHeader(exePath, out UfePackageHeader? header, out long payloadOffset, out long payloadLength) || header == null)
            return new ArchiveOperationResult { Success = false, Message = "No UniZip encrypted payload found in this executable." };

        byte[] cek;
        bool shouldIncrementOpenCount = false;
        if (header.Mode == EncryptionMode.FileToExeNoPassword)
        {
            cek = Convert.FromBase64String(header.PlainCekBase64);
        }
        else
        {
            string machineId = GetExpectedUnlockId(header, overrideMachineId);

            string? effectivePassword = openPassword;
            if (string.IsNullOrWhiteSpace(effectivePassword) &&
                header.Mode == EncryptionMode.OneTimeSameKeyProductId &&
                !string.IsNullOrWhiteSpace(header.ProductId))
            {
                effectivePassword = TryLoadCachedPassword(header.MasterKeyHashBase64, header.ProductId);
            }

            if (string.IsNullOrWhiteSpace(effectivePassword))
                return new ArchiveOperationResult { Success = false, Message = "Open password is required to unlock this file." };

            byte[] expectedHash = Convert.FromBase64String(header.MasterKeyHashBase64);
            var validation = UnlockPasswordService.ValidateOpenPassword(effectivePassword, machineId, expectedHash, utcNow);
            if (!validation.IsValid)
                return new ArchiveOperationResult { Success = false, Message = validation.ErrorMessage };

            if (validation.MaxOpenCount > 0)
            {
                int currentOpens = GetOpenCount(header.PackageId);
                if (currentOpens >= validation.MaxOpenCount)
                    return new ArchiveOperationResult { Success = false, Message = $"Maximum opening limit ({validation.MaxOpenCount}) reached." };
                shouldIncrementOpenCount = true;
            }

            // Unwrap CEK
            try
            {
                byte[] wrappedCek = Convert.FromBase64String(header.WrappedCekBase64);
                byte[] wrapNonce = Convert.FromBase64String(header.WrapNonceBase64);
                byte[] wrapTag = Convert.FromBase64String(header.WrapTagBase64);
                cek = new byte[wrappedCek.Length];
                using var wrapAes = new AesGcm(validation.MasterKey, TagSize);
                wrapAes.Decrypt(wrapNonce, wrappedCek, wrapTag, cek);
            }
            catch (CryptographicException)
            {
                return new ArchiveOperationResult { Success = false, Message = "Failed to unwrap decryption key." };
            }

            if (header.Mode == EncryptionMode.OneTimeSameKeyProductId && !string.IsNullOrWhiteSpace(header.ProductId))
            {
                SaveCachedPassword(header.MasterKeyHashBase64, header.ProductId, effectivePassword);
            }
        }

        // Decrypt payload
        byte[] encryptedPayload = new byte[payloadLength];
        using (var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            fs.Seek(payloadOffset, SeekOrigin.Begin);
            fs.ReadExactly(encryptedPayload);
        }

        byte[] payloadNonce = Convert.FromBase64String(header.PayloadNonceBase64);
        byte[] payloadTag = Convert.FromBase64String(header.PayloadTagBase64);
        byte[] plainZip = new byte[encryptedPayload.Length];

        try
        {
            using var aes = new AesGcm(cek, TagSize);
            aes.Decrypt(payloadNonce, encryptedPayload, payloadTag, plainZip, FooterMagic);
        }
        catch (CryptographicException)
        {
            return new ArchiveOperationResult { Success = false, Message = "Payload integrity check failed (corrupted or tampered file)." };
        }

        if (shouldIncrementOpenCount)
        {
            IncrementOpenCount(header.PackageId);
        }

        Directory.CreateDirectory(outputDirectory);
        string fullOut = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDirectory));
        string fullOutWithSep = fullOut + Path.DirectorySeparatorChar;
        int extracted = 0;

        using var ms = new MemoryStream(plainZip);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            string dest = Path.GetFullPath(Path.Combine(fullOut, entry.FullName));
            if (!dest.StartsWith(fullOutWithSep, StringComparison.OrdinalIgnoreCase) &&
                !dest.Equals(fullOut, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
            {
                Directory.CreateDirectory(dest);
            }
            else
            {
                string? dir = Path.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                entry.ExtractToFile(dest, overwrite: true);
                extracted++;
            }
        }

        return new ArchiveOperationResult
        {
            Success = true,
            OutputPath = outputDirectory,
            ProcessedFiles = extracted,
            Message = $"Unlocked and extracted {extracted} file(s) to {outputDirectory}."
        };
    }

    private static string UsageFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UniZip", "usage.json");

    private static string KeyCacheFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UniZip", "unlocked_keys.json");

    private static int GetOpenCount(string packageId)
    {
        try
        {
            if (!File.Exists(UsageFilePath)) return 0;
            var map = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(UsageFilePath));
            return map != null && map.TryGetValue(packageId, out int count) ? count : 0;
        }
        catch { return 0; }
    }

    private static void IncrementOpenCount(string packageId)
    {
        try
        {
            string? dir = Path.GetDirectoryName(UsageFilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            Dictionary<string, int> map = File.Exists(UsageFilePath)
                ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(UsageFilePath)) ?? []
                : [];
            map[packageId] = map.TryGetValue(packageId, out int c) ? c + 1 : 1;
            File.WriteAllText(UsageFilePath, JsonSerializer.Serialize(map));
        }
        catch { }
    }

    private const string LicenseRegistryPath = @"Software\Agentech\UniZip\Licenses";

    private static string LicenseFallbackPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UniZip", "licenses.dat");

    private static byte[] EncryptForMachine(string plainText, string fileUnlockId)
    {
        byte[] key = SHA256.HashData(Encoding.UTF8.GetBytes($"UNIZIP-REMEMBER-V2:{HardwareIdService.NormalizeMachineId(fileUnlockId)}"));
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] plain = Encoding.UTF8.GetBytes(plainText);
        byte[] cipher = new byte[plain.Length];
        byte[] tag = new byte[TagSize];
        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Encrypt(nonce, plain, cipher, tag);
        }
        byte[] blob = new byte[NonceSize + TagSize + cipher.Length];
        Buffer.BlockCopy(nonce, 0, blob, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, blob, NonceSize, TagSize);
        Buffer.BlockCopy(cipher, 0, blob, NonceSize + TagSize, cipher.Length);
        return blob;
    }

    private static string? DecryptForMachine(byte[] blob, string fileUnlockId)
    {
        if (blob.Length < NonceSize + TagSize) return null;
        try
        {
            byte[] key = SHA256.HashData(Encoding.UTF8.GetBytes($"UNIZIP-REMEMBER-V2:{HardwareIdService.NormalizeMachineId(fileUnlockId)}"));
            byte[] nonce = blob[..NonceSize];
            byte[] tag = blob[NonceSize..(NonceSize + TagSize)];
            byte[] cipher = blob[(NonceSize + TagSize)..];
            byte[] plain = new byte[cipher.Length];
            using (var aes = new AesGcm(key, TagSize))
            {
                aes.Decrypt(nonce, cipher, tag, plain);
            }
            return Encoding.UTF8.GetString(plain);
        }
        catch
        {
            return null;
        }
    }

    private static string MakePkgRegName(UfePackageHeader header) => $"PKG_{header.PackageId}";

    private static string MakeProdRegName(UfePackageHeader header)
    {
        string hashPrefix = header.MasterKeyHashBase64.Length >= 16
            ? header.MasterKeyHashBase64[..16]
            : header.MasterKeyHashBase64;
        return $"PROD_{hashPrefix}_{header.ProductId}";
    }

    public static string? TryGetRememberedPassword(UfePackageHeader header, string? fileUnlockId = null)
    {
        string scope = fileUnlockId ?? GetExpectedUnlockId(header);
        string pkgName = MakePkgRegName(header);
        string? prodName = !string.IsNullOrWhiteSpace(header.ProductId) ? MakeProdRegName(header) : null;

        // 1. Try Windows Registry (HKCU\Software\Agentech\UniZip\Licenses)
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(LicenseRegistryPath, writable: false);
            if (key != null)
            {
                byte[]? blob = key.GetValue(pkgName) as byte[];
                if (blob == null && prodName != null)
                    blob = key.GetValue(prodName) as byte[];
                if (blob != null)
                {
                    string? pw = DecryptForMachine(blob, scope);
                    if (!string.IsNullOrEmpty(pw)) return pw;
                }
            }
        }
        catch { }

        // 2. Fallback to encrypted local store (%LOCALAPPDATA%\UniZip\licenses.dat)
        try
        {
            if (File.Exists(LicenseFallbackPath))
            {
                var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(LicenseFallbackPath));
                if (map != null)
                {
                    string? b64 = map.TryGetValue(pkgName, out string? v1) ? v1
                        : (prodName != null && map.TryGetValue(prodName, out string? v2) ? v2 : null);
                    if (!string.IsNullOrEmpty(b64))
                        return DecryptForMachine(Convert.FromBase64String(b64), scope);
                }
            }
        }
        catch { }

        return null;
    }

    public static void RememberVerifiedPassword(UfePackageHeader header, string verifiedPassword, string? fileUnlockId = null)
    {
        if (string.IsNullOrWhiteSpace(verifiedPassword)) return;
        string scope = fileUnlockId ?? GetExpectedUnlockId(header);
        byte[] blob = EncryptForMachine(verifiedPassword, scope);
        string pkgName = MakePkgRegName(header);
        string? prodName = !string.IsNullOrWhiteSpace(header.ProductId) ? MakeProdRegName(header) : null;

        // 1. Write to Windows Registry
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(LicenseRegistryPath, writable: true);
            key?.SetValue(pkgName, blob, Microsoft.Win32.RegistryValueKind.Binary);
            if (prodName != null)
                key?.SetValue(prodName, blob, Microsoft.Win32.RegistryValueKind.Binary);
        }
        catch { }

        // 2. Also persist encrypted blob in %LOCALAPPDATA%\UniZip\licenses.dat
        try
        {
            string? dir = Path.GetDirectoryName(LicenseFallbackPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            Dictionary<string, string> map = File.Exists(LicenseFallbackPath)
                ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(LicenseFallbackPath)) ?? []
                : [];
            string b64 = Convert.ToBase64String(blob);
            map[pkgName] = b64;
            if (prodName != null) map[prodName] = b64;
            File.WriteAllText(LicenseFallbackPath, JsonSerializer.Serialize(map));
        }
        catch { }
    }

    public static void ForgetRememberedPassword(UfePackageHeader header)
    {
        string pkgName = MakePkgRegName(header);
        string? prodName = !string.IsNullOrWhiteSpace(header.ProductId) ? MakeProdRegName(header) : null;

        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(LicenseRegistryPath, writable: true);
            if (key != null)
            {
                key.DeleteValue(pkgName, throwOnMissingValue: false);
                if (prodName != null) key.DeleteValue(prodName, throwOnMissingValue: false);
            }
        }
        catch { }

        try
        {
            if (File.Exists(LicenseFallbackPath))
            {
                var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(LicenseFallbackPath));
                if (map != null)
                {
                    map.Remove(pkgName);
                    if (prodName != null) map.Remove(prodName);
                    File.WriteAllText(LicenseFallbackPath, JsonSerializer.Serialize(map));
                }
            }
        }
        catch { }
    }

    private static string? TryLoadCachedPassword(string masterKeyHash, string productId)
    {
        try
        {
            if (!File.Exists(KeyCacheFilePath)) return null;
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(KeyCacheFilePath));
            string k = $"{masterKeyHash}|{productId}";
            return map != null && map.TryGetValue(k, out string? pw) ? pw : null;
        }
        catch { return null; }
    }

    private static void SaveCachedPassword(string masterKeyHash, string productId, string password)
    {
        try
        {
            string? dir = Path.GetDirectoryName(KeyCacheFilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            Dictionary<string, string> map = File.Exists(KeyCacheFilePath)
                ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(KeyCacheFilePath)) ?? []
                : [];
            map[$"{masterKeyHash}|{productId}"] = password;
            File.WriteAllText(KeyCacheFilePath, JsonSerializer.Serialize(map));
        }
        catch { }
    }
}
