using System.Text.Json;

namespace UniZip.Core.Models;

public enum AppLanguage
{
    Khmer = 0,
    English = 1
}

public enum AppThemeMode
{
    System = 0,
    Dark = 1,
    Light = 2
}

public sealed record ColorPaletteDefinition(
    string Name,
    string AccentHex,
    string SurfaceHex,
    string[] SwatchHexes);

public sealed class UniZipSettings
{
    public const string DefaultPrimaryFont = "Segoe UI";
    public const string DefaultKhmerFont = "AgentosUI";
    public const double DefaultFontSize = 11;
    public const double DefaultKhmerLineHeight = 1.25;
    public const int CurrentTypographyDefaultsVersion = 1;

    public AppLanguage Language { get; set; } = AppLanguage.Khmer;
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
    public string ColorPaletteName { get; set; } = ColorPalettes.DefaultPaletteName;
    public string PrimaryFont { get; set; } = DefaultPrimaryFont;
    public string KhmerFallbackFont { get; set; } = DefaultKhmerFont;
    public double FontSize { get; set; } = DefaultFontSize;
    public double KhmerLineHeight { get; set; } = DefaultKhmerLineHeight;
    public int TypographyDefaultsVersion { get; set; } = 0;
    public bool ShowShortcutHintsBar { get; set; } = true;
    public ArchiveFormat DefaultArchiveFormat { get; set; } = ArchiveFormat.SevenZip;
    public CompressionLevelOption DefaultCompressionLevel { get; set; } = CompressionLevelOption.Normal;
    public string Custom7zPath { get; set; } = string.Empty;
    public HardwareBindingFlags DefaultBindingFlags { get; set; } = HardwareBindingFlags.SystemBios | HardwareBindingFlags.Disk;
    public bool DefaultBackupAsBak { get; set; } = true;
    public string LastDirectory { get; set; } = string.Empty;

    public string BuildFontFamilyString()
    {
        string primary = string.IsNullOrWhiteSpace(PrimaryFont) ? DefaultPrimaryFont : PrimaryFont.Trim();
        string khmer = string.IsNullOrWhiteSpace(KhmerFallbackFont) ? DefaultKhmerFont : KhmerFallbackFont.Trim();
        return string.Equals(primary, khmer, StringComparison.OrdinalIgnoreCase)
            ? primary : $"{primary}, {khmer}";
    }

    public double GetComputedLineHeight(double? sizeOverride = null)
    {
        double size = sizeOverride ?? (FontSize >= 8 && FontSize <= 24 ? FontSize : DefaultFontSize);
        double mult = KhmerLineHeight >= 1.0 && KhmerLineHeight <= 2.2 ? KhmerLineHeight : DefaultKhmerLineHeight;
        return Math.Round(size * mult, 2);
    }

    public void NormalizeTypography()
    {
        if (string.IsNullOrWhiteSpace(PrimaryFont)) PrimaryFont = DefaultPrimaryFont;
        if (string.IsNullOrWhiteSpace(KhmerFallbackFont)) KhmerFallbackFont = DefaultKhmerFont;
        if (FontSize < 8 || FontSize > 24 || double.IsNaN(FontSize)) FontSize = DefaultFontSize;
        if (KhmerLineHeight < 1.0 || KhmerLineHeight > 2.2 || double.IsNaN(KhmerLineHeight))
            KhmerLineHeight = DefaultKhmerLineHeight;
    }

    public static string SettingsFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UniZip", "settings.json");

    public static UniZipSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                var loaded = DeserializeAndMigrate(json, out bool migrated);
                if (migrated)
                    loaded.Save();
                return loaded;
            }
        }
        catch
        {
            // Fall back to defaults on corrupt settings
        }
        return new UniZipSettings { TypographyDefaultsVersion = CurrentTypographyDefaultsVersion };
    }

    public static UniZipSettings DeserializeAndMigrate(string json, out bool migrated)
    {
        migrated = false;
        var loaded = JsonSerializer.Deserialize<UniZipSettings>(json);
        if (loaded == null)
            return new UniZipSettings { TypographyDefaultsVersion = CurrentTypographyDefaultsVersion };

        if (string.IsNullOrWhiteSpace(loaded.ColorPaletteName))
            loaded.ColorPaletteName = ColorPalettes.DefaultPaletteName;

        if (loaded.TypographyDefaultsVersion < CurrentTypographyDefaultsVersion)
        {
            loaded.PrimaryFont = DefaultPrimaryFont;
            loaded.KhmerFallbackFont = DefaultKhmerFont;
            loaded.FontSize = DefaultFontSize;
            loaded.KhmerLineHeight = DefaultKhmerLineHeight;
            loaded.TypographyDefaultsVersion = CurrentTypographyDefaultsVersion;
            migrated = true;
        }

        loaded.NormalizeTypography();
        return loaded;
    }

    public void Save()
    {
        try
        {
            string? dir = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsFilePath, json);
        }
        catch
        {
            // Ignore IO errors during persistence
        }
    }
}
