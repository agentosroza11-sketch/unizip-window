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
    public AppLanguage Language { get; set; } = AppLanguage.Khmer;
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
    public string PrimaryFont { get; set; } = "AgentosUI";
    public string KhmerFallbackFont { get; set; } = "AgentosUI";
    public double FontSize { get; set; } = 10;
    public bool ShowShortcutHintsBar { get; set; } = true;
    public ArchiveFormat DefaultArchiveFormat { get; set; } = ArchiveFormat.SevenZip;
    public CompressionLevelOption DefaultCompressionLevel { get; set; } = CompressionLevelOption.Normal;
    public string Custom7zPath { get; set; } = string.Empty;
    public HardwareBindingFlags DefaultBindingFlags { get; set; } = HardwareBindingFlags.SystemBios | HardwareBindingFlags.Disk;
    public bool DefaultBackupAsBak { get; set; } = true;
    public string LastDirectory { get; set; } = string.Empty;

    public static string SettingsFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UniZip", "settings.json");

    public static UniZipSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                var loaded = JsonSerializer.Deserialize<UniZipSettings>(json);
                if (loaded != null) return loaded;
            }
        }
        catch
        {
            // Fall back to defaults on corrupt settings
        }
        return new UniZipSettings();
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
