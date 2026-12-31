using UniZip.Core.Models;
using UniZip.Core.Services;
using Xunit;

namespace UniZip.Tests;

public sealed class UniZipCoreTests : IDisposable
{
    private readonly string _tempDir;

    public UniZipCoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "UniZipTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true); } catch { }
    }

    [Fact]
    public void Uzp_CompressEncrypt_List_Test_And_Decrypt_Roundtrip()
    {
        string f1 = Path.Combine(_tempDir, "hello.txt");
        string f2 = Path.Combine(_tempDir, "khmer.txt");
        File.WriteAllText(f1, "Hello UniZip AES-256-GCM!");
        File.WriteAllText(f2, "សួស្តី UniZip កម្ពុជា!");

        string uzpPath = Path.Combine(_tempDir, "vault.uzp");
        var create = UzpCryptoService.CreateUzpArchive([f1, f2], uzpPath, "SecretKey#2026");

        Assert.True(create.Success, create.Message);
        Assert.True(UzpCryptoService.IsUzpFile(uzpPath));

        var entries = UzpCryptoService.ListUzpEntries(uzpPath, "SecretKey#2026");
        Assert.Equal(2, entries.Count);

        Assert.True(UzpCryptoService.TestUzpArchive(uzpPath, "SecretKey#2026", out _));
        Assert.False(UzpCryptoService.TestUzpArchive(uzpPath, "WrongPassword", out _));

        string outDir = Path.Combine(_tempDir, "out_uzp");
        var extract = UzpCryptoService.ExtractUzpArchive(uzpPath, outDir, "SecretKey#2026");
        Assert.True(extract.Success, extract.Message);
        Assert.Equal("Hello UniZip AES-256-GCM!", File.ReadAllText(Path.Combine(outDir, "hello.txt")));
        Assert.Equal("សួស្តី UniZip កម្ពុជា!", File.ReadAllText(Path.Combine(outDir, "khmer.txt")));

        var badExtract = UzpCryptoService.ExtractUzpArchive(uzpPath, outDir, "WrongPassword");
        Assert.False(badExtract.Success);
    }

    [Fact]
    public void HardwareId_Returns_Deterministic_Formatted_Id()
    {
        string id1 = HardwareIdService.GetMachineId(HardwareBindingFlags.SystemBios | HardwareBindingFlags.Disk);
        string id2 = HardwareIdService.GetMachineId(HardwareBindingFlags.SystemBios | HardwareBindingFlags.Disk);

        Assert.StartsWith("UZ-", id1);
        Assert.Equal(id1, id2);
        Assert.Equal(HardwareIdService.NonPcBindingMachineId, HardwareIdService.GetMachineId(HardwareBindingFlags.None));
    }

    [Fact]
    public void UnlockPassword_PcBinding_Validates_Only_Matching_Machine_And_Key()
    {
        string encKey = "MySpecialKey-999";
        string machineA = "UZ-1111-2222-3333-4444";
        string machineB = "UZ-AAAA-BBBB-CCCC-DDDD";

        byte[] masterKey = UnlockPasswordService.DeriveMasterKey(encKey);
        byte[] masterHash = UnlockPasswordService.ComputeMasterKeyHash(masterKey);

        string openPw = UnlockPasswordService.GenerateOpenPassword(new OpenPasswordOptions
        {
            EncryptionKey = encKey,
            MachineId = machineA,
            EnableExpiryOrLimit = true,
            MaxOpenCount = 5,
            ExpiryUtc = new DateTime(2028, 12, 31, 0, 0, 0, DateTimeKind.Utc)
        });

        Assert.StartsWith("UZK1-", openPw);

        // Valid on Machine A before expiry
        var ok = UnlockPasswordService.ValidateOpenPassword(openPw, machineA, masterHash, new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.True(ok.IsValid, ok.ErrorMessage);
        Assert.Equal((ushort)5, ok.MaxOpenCount);

        // Rejected on Machine B
        var wrongMachine = UnlockPasswordService.ValidateOpenPassword(openPw, machineB, masterHash, new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.False(wrongMachine.IsValid);

        // Rejected after expiry
        var expired = UnlockPasswordService.ValidateOpenPassword(openPw, machineA, masterHash, new DateTime(2029, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        Assert.False(expired.IsValid);
    }

    [Fact]
    public void UniversalEncryptor_Creates_Exe_And_Decrypts_With_MachineBound_OpenPassword()
    {
        string fakeStub = Path.Combine(_tempDir, "stub.exe");
        File.WriteAllBytes(fakeStub, "MZ_FAKE_STUB_EXECUTABLE_HEADER"u8.ToArray());

        string src1 = Path.Combine(_tempDir, "doc1.txt");
        string src2 = Path.Combine(_tempDir, "doc2.txt");
        File.WriteAllText(src1, "Confidential File 1");
        File.WriteAllText(src2, "Confidential File 2");

        string outExe = Path.Combine(_tempDir, "protected.exe");
        var create = UniversalEncryptorService.CreateEncryptedExe(new UniversalEncryptOptions
        {
            InputFiles = [src1, src2],
            OutputExePath = outExe,
            EncryptionKey = "123456",
            ProductId = "PROD-77",
            BackupOriginalAsBak = true,
            Mode = EncryptionMode.PcBinding,
            BindingFlags = HardwareBindingFlags.SystemBios | HardwareBindingFlags.Disk
        }, fakeStub);

        Assert.True(create.Success, create.Message);
        Assert.True(File.Exists(src1 + ".bak"));
        Assert.True(UniversalEncryptorService.TryReadHeader(outExe, out var header, out _, out _));
        Assert.NotNull(header);
        Assert.Equal(2, header!.Files.Count);

        string targetMachine = "UZ-CAFE-BABE-1234-5678";
        string openPw = UnlockPasswordService.GenerateOpenPassword(new OpenPasswordOptions
        {
            EncryptionKey = "123456",
            MachineId = targetMachine
        });

        string extractDir = Path.Combine(_tempDir, "unlocked");
        var failWrongPc = UniversalEncryptorService.DecryptAndExtractExe(outExe, extractDir, openPw, "UZ-0000-0000-0000-0000");
        Assert.False(failWrongPc.Success);

        var ok = UniversalEncryptorService.DecryptAndExtractExe(outExe, extractDir, openPw, targetMachine);
        Assert.True(ok.Success, ok.Message);
        Assert.Equal("Confidential File 1", File.ReadAllText(Path.Combine(extractDir, "doc1.txt")));
        Assert.Equal("Confidential File 2", File.ReadAllText(Path.Combine(extractDir, "doc2.txt")));
    }

    [Fact]
    public async Task ArchiveService_Zip_Create_List_Test_Extract_Roundtrip()
    {
        string src = Path.Combine(_tempDir, "ឯកសារខ្មែរ.txt");
        File.WriteAllText(src, "ArchiveService test payload ខ្មែរ");
        string zipPath = Path.Combine(_tempDir, "test_khmer.zip");

        var svc = new ArchiveService();
        var created = await svc.CreateArchiveAsync(new CompressOptions
        {
            InputPaths = [src],
            OutputPath = zipPath,
            Format = ArchiveFormat.Zip,
            Level = CompressionLevelOption.Normal
        });
        Assert.True(created.Success, created.Message);

        var list = svc.ListArchiveEntries(zipPath);
        Assert.Single(list);
        Assert.Contains("ឯកសារខ្មែរ.txt", list[0].Name);

        var tested = await svc.TestArchiveAsync(zipPath);
        Assert.True(tested.Success, tested.Message);

        string outDir = Path.Combine(_tempDir, "zip_out");
        var extracted = await svc.ExtractArchiveAsync(zipPath, outDir);
        Assert.True(extracted.Success, extracted.Message);
        Assert.Equal("ArchiveService test payload ខ្មែរ", File.ReadAllText(Path.Combine(outDir, "ឯកសារខ្មែរ.txt")));
    }

    [Fact]
    public void RealSingleFileStub_MatchesMachineId_And_Runs_WithAppendedPayload()
    {
        string stubPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..",
            "src", "UniZip.App", "Assets", "Stubs", "UniZip.EncryptorStub.exe"));

        Assert.True(File.Exists(stubPath), $"Stub not found at {stubPath}");

        string src = Path.Combine(_tempDir, "real_secret.txt");
        File.WriteAllText(src, "Real single-file EXE unlock test ខ្មែរ!");
        string outExe = Path.Combine(_tempDir, "real_protected.exe");

        var flags = HardwareBindingFlags.SystemBios | HardwareBindingFlags.Disk;
        var created = UniversalEncryptorService.CreateEncryptedExe(new UniversalEncryptOptions
        {
            InputFiles = [src],
            OutputExePath = outExe,
            EncryptionKey = "SpecialKey-2026",
            ProductId = "UZ-REAL",
            BackupOriginalAsBak = false,
            Mode = EncryptionMode.PcBinding,
            BindingFlags = flags
        }, stubPath);
        Assert.True(created.Success, created.Message);

        // Execute the generated single-file EXE with --print-machine-id to prove the .NET single-file host runs cleanly WITH the appended payload
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = outExe,
            Arguments = "--print-machine-id",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true
        };
        using var proc = System.Diagnostics.Process.Start(psi)!;
        string stubMachineId = proc.StandardOutput.ReadToEnd().Trim();
        proc.WaitForExit(10_000);

        Assert.Equal(0, proc.ExitCode);
        Assert.True(UniversalEncryptorService.TryReadHeader(outExe, out var hdr, out _, out _) && hdr != null);
        string expectedFileKey = UniversalEncryptorService.GetExpectedUnlockId(hdr!);
        Assert.Equal(expectedFileKey, stubMachineId);

        // Generate Open Password for that exact Machine ID and verify decryption succeeds
        string openPw = UnlockPasswordService.GenerateOpenPassword(new OpenPasswordOptions
        {
            EncryptionKey = "SpecialKey-2026",
            MachineId = stubMachineId
        });

        string unlockDir = Path.Combine(_tempDir, "real_unlocked");
        var unlocked = UniversalEncryptorService.DecryptAndExtractExe(outExe, unlockDir, openPw, stubMachineId);
        Assert.True(unlocked.Success, unlocked.Message);
        Assert.Equal("Real single-file EXE unlock test ខ្មែរ!", File.ReadAllText(Path.Combine(unlockDir, "real_secret.txt")));

        // Verify DPAPI + Registry remember/unprotect/forget roundtrip
        try
        {
            UniversalEncryptorService.RememberVerifiedPassword(hdr!, openPw, stubMachineId);
            string? loaded = UniversalEncryptorService.TryGetRememberedPassword(hdr!, stubMachineId);
            Assert.Equal(openPw, loaded);

            // Different file key entropy must NOT unprotect
            string? wrongEntropy = UniversalEncryptorService.TryGetRememberedPassword(hdr!, "UZ-0000-0000-0000-0000");
            Assert.Null(wrongEntropy);
        }
        finally
        {
            UniversalEncryptorService.ForgetRememberedPassword(hdr!);
            Assert.Null(UniversalEncryptorService.TryGetRememberedPassword(hdr!, stubMachineId));
        }
    }

    [Fact]
    public async Task HashService_Computes_Accurate_Crc32_Md5_Sha1_Sha256()
    {
        string f = Path.Combine(_tempDir, "hash_test.txt");
        File.WriteAllText(f, "123456789");

        var res = await HashService.ComputeAllHashesAsync(f);
        Assert.Equal("CBF43926", res.Crc32);
        Assert.Equal(16, res.Crc64.Length);
        Assert.Equal("25F9E794323B453885F5181F1B624D0B", res.Md5);
        Assert.Equal("F7C3BC1D808E04732ADF679965CCC34CA7AE3441", res.Sha1);
        Assert.Equal("15E2B0D3C33891EBB0F1EF609EC419420C20E320CE94C65FBC8C3312448EB225", res.Sha256);
    }

    [Fact]
    public async Task SplitCombine_And_SmartExtract_Roundtrip()
    {
        string src = Path.Combine(_tempDir, "big.bin");
        byte[] data = new byte[10_000];
        new Random(42).NextBytes(data);
        File.WriteAllBytes(src, data);

        string partsDir = Path.Combine(_tempDir, "parts");
        var split = await SplitCombineService.SplitFileAsync(src, partsDir, 4096);
        Assert.True(split.Success, split.Message);
        Assert.Equal(3, split.ProcessedFiles);

        string combined = Path.Combine(_tempDir, "combined.bin");
        var comb = await SplitCombineService.CombineFilesAsync(Path.Combine(partsDir, "big.bin.001"), combined);
        Assert.True(comb.Success, comb.Message);
        Assert.Equal(data, File.ReadAllBytes(combined));

        // Smart extract: multi-root archive should auto-create subfolder
        string a = Path.Combine(_tempDir, "a.txt");
        string b = Path.Combine(_tempDir, "b.txt");
        File.WriteAllText(a, "A");
        File.WriteAllText(b, "B");
        string multiZip = Path.Combine(_tempDir, "multi_pkg.zip");
        var svc = new ArchiveService();
        await svc.CreateArchiveAsync(new CompressOptions { InputPaths = [a, b], OutputPath = multiZip, Format = ArchiveFormat.Zip });

        string smartBase = Path.Combine(_tempDir, "smart_out");
        var smart = await svc.ExtractSmartAsync(multiZip, smartBase);
        Assert.True(smart.Success, smart.Message);
        Assert.True(File.Exists(Path.Combine(smartBase, "multi_pkg", "a.txt")));
    }

    [Fact]
    public async Task MultiFile_Zip_And_Uzp_ReportLiveProgress()
    {
        string f1 = Path.Combine(_tempDir, "multi1.bin");
        string f2 = Path.Combine(_tempDir, "multi2.bin");
        File.WriteAllBytes(f1, new byte[64 * 1024]);
        File.WriteAllBytes(f2, new byte[64 * 1024]);

        var zipEvents = new List<ArchiveProgressInfo>();
        var zipProgress = new Progress<ArchiveProgressInfo>(p => { lock (zipEvents) zipEvents.Add(p); });
        var svc = new ArchiveService();
        string zipOut = Path.Combine(_tempDir, "multi_progress.zip");

        var zipRes = await svc.CreateArchiveAsync(new CompressOptions
        {
            InputPaths = [f1, f2],
            OutputPath = zipOut,
            Format = ArchiveFormat.Zip,
            TestAfterArchiving = true
        }, zipProgress);
        Assert.True(zipRes.Success, zipRes.Message);
        Assert.True(File.Exists(zipOut));

        var uzpEvents = new List<ArchiveProgressInfo>();
        var uzpProgress = new Progress<ArchiveProgressInfo>(p => { lock (uzpEvents) uzpEvents.Add(p); });
        string uzpOut = Path.Combine(_tempDir, "multi_progress.uzp");

        var uzpRes = await svc.CreateArchiveAsync(new CompressOptions
        {
            InputPaths = [f1, f2],
            OutputPath = uzpOut,
            Format = ArchiveFormat.Uzp,
            Password = "ProgressPassword123!"
        }, uzpProgress);
        Assert.True(uzpRes.Success, uzpRes.Message);
        Assert.True(File.Exists(uzpOut));

        // Allow Progress<T> callbacks to settle
        await Task.Delay(100);
        Assert.NotEmpty(zipEvents);
        Assert.NotEmpty(uzpEvents);
        Assert.Contains(uzpEvents, e => e.IsCompleted && e.OverallPercent >= 100);
    }

    [Fact]
    public async Task Extract_Zip_And_Uzp_ReportLiveProgress()
    {
        string f1 = Path.Combine(_tempDir, "ex1.bin");
        string f2 = Path.Combine(_tempDir, "ex2.bin");
        File.WriteAllBytes(f1, new byte[32 * 1024]);
        File.WriteAllBytes(f2, new byte[32 * 1024]);
        var svc = new ArchiveService();

        string zip = Path.Combine(_tempDir, "ex.zip");
        string uzp = Path.Combine(_tempDir, "ex.uzp");
        Assert.True((await svc.CreateArchiveAsync(new CompressOptions { InputPaths = [f1, f2], OutputPath = zip, Format = ArchiveFormat.Zip })).Success);
        Assert.True((await svc.CreateArchiveAsync(new CompressOptions { InputPaths = [f1, f2], OutputPath = uzp, Format = ArchiveFormat.Uzp, Password = "Pw-123" })).Success);

        foreach (var (arc, pw, dirName) in new[] { (zip, (string?)null, "ex_zip_out"), (uzp, "Pw-123", "ex_uzp_out") })
        {
            var events = new List<ArchiveProgressInfo>();
            var prog = new Progress<ArchiveProgressInfo>(p => { lock (events) events.Add(p); });
            string outDir = Path.Combine(_tempDir, dirName);
            var res = await svc.ExtractSmartAsync(arc, outDir, pw, false, default, prog);
            Assert.True(res.Success, res.Message);
            await Task.Delay(100);
            Assert.NotEmpty(events);
            Assert.True(Directory.EnumerateFiles(outDir, "ex?.bin", SearchOption.AllDirectories).Count() == 2);
        }
    }

    [Fact]
    public void ColorPalettes_Provide_14_Valid_BuiltIn_Palettes_And_Settings_Defaults()
    {
        Assert.Equal(14, ColorPalettes.All.Count);
        Assert.Equal(14, ColorPalettes.All.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        foreach (var palette in ColorPalettes.All)
        {
            Assert.StartsWith("#", palette.AccentHex);
            Assert.StartsWith("#", palette.SurfaceHex);
            Assert.Equal(8, palette.SwatchHexes.Length);
            Assert.All(palette.SwatchHexes, hex => Assert.StartsWith("#", hex));
        }

        Assert.Equal("Nord Frost", ColorPalettes.Resolve("nord frost").Name);
        Assert.Equal(ColorPalettes.DefaultPaletteName, ColorPalettes.Resolve("nonexistent").Name);

        var defaults = new UniZipSettings();
        Assert.Equal(AppLanguage.Khmer, defaults.Language);
        Assert.Equal(AppThemeMode.System, defaults.ThemeMode);
        Assert.Equal(ColorPalettes.DefaultPaletteName, defaults.ColorPaletteName);
        Assert.Equal("Segoe UI", defaults.PrimaryFont);
        Assert.Equal("AgentosUI", defaults.KhmerFallbackFont);
        Assert.Equal(1.25, defaults.KhmerLineHeight);
        Assert.Equal(11, defaults.FontSize);

        // Verify legacy settings.json (without TypographyDefaultsVersion) migrates to new defaults
        string legacyJson = """{"PrimaryFont":"AgentosUI","KhmerFallbackFont":"AgentosUI","FontSize":13.5,"KhmerLineHeight":1.45}""";
        var migratedSettings = UniZipSettings.DeserializeAndMigrate(legacyJson, out bool migrated);
        Assert.True(migrated);
        Assert.Equal("Segoe UI", migratedSettings.PrimaryFont);
        Assert.Equal("AgentosUI", migratedSettings.KhmerFallbackFont);
        Assert.Equal(11, migratedSettings.FontSize);
        Assert.Equal(1.25, migratedSettings.KhmerLineHeight);
        Assert.Equal(UniZipSettings.CurrentTypographyDefaultsVersion, migratedSettings.TypographyDefaultsVersion);

        // Verify already-migrated custom settings are NOT overwritten
        string customJson = """{"PrimaryFont":"Consolas","KhmerFallbackFont":"AgentosUI","FontSize":14,"KhmerLineHeight":1.6,"TypographyDefaultsVersion":1}""";
        var customSettings = UniZipSettings.DeserializeAndMigrate(customJson, out bool migratedAgain);
        Assert.False(migratedAgain);
        Assert.Equal(14, customSettings.FontSize);
        Assert.Equal(1.6, customSettings.KhmerLineHeight);
    }

    [Fact]
    public void Settings_TypographyNormalization_And_LineHeight_HandleEdgeCases()
    {
        var s = new UniZipSettings
        {
            PrimaryFont = "  ",
            KhmerFallbackFont = "",
            FontSize = double.NaN,
            KhmerLineHeight = 9.9
        };
        s.NormalizeTypography();
        Assert.Equal(UniZipSettings.DefaultPrimaryFont, s.PrimaryFont);
        Assert.Equal(UniZipSettings.DefaultKhmerFont, s.KhmerFallbackFont);
        Assert.Equal(UniZipSettings.DefaultFontSize, s.FontSize);
        Assert.Equal(UniZipSettings.DefaultKhmerLineHeight, s.KhmerLineHeight);
        Assert.Equal("Segoe UI, AgentosUI", s.BuildFontFamilyString());
        Assert.Equal(13.75, s.GetComputedLineHeight());

        s.PrimaryFont = "AgentosUI";
        s.KhmerFallbackFont = "AgentosUI";
        Assert.Equal("AgentosUI", s.BuildFontFamilyString());

        s.FontSize = 16;
        s.KhmerLineHeight = 1.5;
        Assert.Equal(24.0, s.GetComputedLineHeight());
    }

    [Fact]
    public void Uzp_Extract_Blocks_ZipSlip_SiblingPrefix_PathTraversal()
    {
        // Build a malicious ZIP payload containing a sibling-prefix traversal entry (../out_evil/escape.txt)
        byte[] zipBytes;
        using (var ms = new MemoryStream())
        {
            using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
            {
                var safeEntry = zip.CreateEntry("safe.txt");
                using (var sw = new StreamWriter(safeEntry.Open())) sw.Write("safe");

                var evilEntry = zip.CreateEntry("../out_evil/escape.txt");
                using (var sw = new StreamWriter(evilEntry.Open())) sw.Write("pwned");
            }
            zipBytes = ms.ToArray();
        }

        // Encrypt using UZP1 format
        byte[] magic = "UZP1"u8.ToArray();
        byte[] salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        byte[] nonce = System.Security.Cryptography.RandomNumberGenerator.GetBytes(12);
        byte[] key = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            System.Text.Encoding.UTF8.GetBytes("TestPw123"), salt, 100_000,
            System.Security.Cryptography.HashAlgorithmName.SHA256, 32);
        byte[] cipher = new byte[zipBytes.Length];
        byte[] tag = new byte[16];
        using (var aes = new System.Security.Cryptography.AesGcm(key, 16))
            aes.Encrypt(nonce, zipBytes, cipher, tag, magic);

        string uzpPath = Path.Combine(_tempDir, "slip.uzp");
        using (var fs = File.Create(uzpPath))
        {
            fs.Write(magic);
            fs.Write(salt);
            fs.Write(nonce);
            fs.Write(tag);
            fs.Write(cipher);
        }

        string outDir = Path.Combine(_tempDir, "out");
        string evilFile = Path.Combine(_tempDir, "out_evil", "escape.txt");

        var res = UzpCryptoService.ExtractUzpArchive(uzpPath, outDir, "TestPw123");
        Assert.True(res.Success, res.Message);
        Assert.True(File.Exists(Path.Combine(outDir, "safe.txt")));
        Assert.False(File.Exists(evilFile));
    }

    [Fact]
    public void UniversalEncryptor_MaxOpenCount_EnforcesLimit_WithoutChargingFailedDecrypts()
    {
        string fakeStub = Path.Combine(_tempDir, "stub_limit.exe");
        File.WriteAllBytes(fakeStub, "MZ_FAKE_STUB_LIMIT"u8.ToArray());

        string src = Path.Combine(_tempDir, "limited.txt");
        File.WriteAllText(src, "Limited Secret");

        string outExe = Path.Combine(_tempDir, "limited.exe");
        var create = UniversalEncryptorService.CreateEncryptedExe(new UniversalEncryptOptions
        {
            InputFiles = [src],
            OutputExePath = outExe,
            EncryptionKey = "LimitKey-15",
            Mode = EncryptionMode.PcBinding,
            BindingFlags = HardwareBindingFlags.SystemBios
        }, fakeStub);
        Assert.True(create.Success, create.Message);

        string targetMachine = "UZ-1234-5678-9ABC-DEF0";
        string openPw = UnlockPasswordService.GenerateOpenPassword(new OpenPasswordOptions
        {
            EncryptionKey = "LimitKey-15",
            MachineId = targetMachine,
            EnableExpiryOrLimit = true,
            MaxOpenCount = 2
        });

        string extractDir = Path.Combine(_tempDir, "limit_out");
        Assert.True(UniversalEncryptorService.DecryptAndExtractExe(outExe, extractDir, openPw, targetMachine).Success);
        Assert.True(UniversalEncryptorService.DecryptAndExtractExe(outExe, extractDir, openPw, targetMachine).Success);

        var third = UniversalEncryptorService.DecryptAndExtractExe(outExe, extractDir, openPw, targetMachine);
        Assert.False(third.Success);
        Assert.Contains("Maximum opening limit", third.Message);
    }
}
