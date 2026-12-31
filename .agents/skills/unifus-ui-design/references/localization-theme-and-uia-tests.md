# Localization, Settings Persistence, Accessibility & UIA3 Tests

## 1. Settings Model & Persistence (`Services/AppSettingsService.cs`)

Persist settings as indented JSON in `%LOCALAPPDATA%\<AppName>\settings.json` and raise
`SettingsChanged` on every `Save()` so `MainWindow` and all loaded pages refresh live without
restarting the app.

```csharp
public enum AppLanguage { Khmer, English }
public enum AppThemeMode { System, Dark, Light }

public sealed class AppSettings
{
    public const string DefaultPrimaryFont = "Segoe UI";
    public const string DefaultKhmerFont = "AgentosUI";
    public const double DefaultFontSize = 11.0;
    public const double DefaultLineHeightMultiplier = 1.25;

    public AppLanguage Language { get; set; } = AppLanguage.Khmer;
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
    public string PrimaryFont { get; set; } = DefaultPrimaryFont;
    public string KhmerFont { get; set; } = DefaultKhmerFont;
    public double FontSize { get; set; } = DefaultFontSize;
    public double LineHeightMultiplier { get; set; } = DefaultLineHeightMultiplier;
    public bool ShowShortcutHintsBar { get; set; } = true;

    public string BuildFontFamilyString()
    {
        string primary = string.IsNullOrWhiteSpace(PrimaryFont) ? DefaultPrimaryFont : PrimaryFont.Trim();
        string khmer = string.IsNullOrWhiteSpace(KhmerFont) ? DefaultKhmerFont : KhmerFont.Trim();
        return string.Equals(primary, khmer, StringComparison.OrdinalIgnoreCase)
            ? primary : $"{primary}, {khmer}";
    }

    public double GetComputedLineHeight(double? sizeOverride = null)
    {
        double size = sizeOverride ?? (FontSize > 0 ? FontSize : DefaultFontSize);
        double mult = LineHeightMultiplier > 0 ? LineHeightMultiplier : DefaultLineHeightMultiplier;
        return Math.Round(size * mult, 2);
    }

    public void NormalizeTypography()
    {
        if (string.IsNullOrWhiteSpace(PrimaryFont)) PrimaryFont = DefaultPrimaryFont;
        if (string.IsNullOrWhiteSpace(KhmerFont)) KhmerFont = DefaultKhmerFont;
        if (FontSize < 8 || FontSize > 24 || double.IsNaN(FontSize)) FontSize = DefaultFontSize;
        if (LineHeightMultiplier < 1.0 || LineHeightMultiplier > 2.2 || double.IsNaN(LineHeightMultiplier))
            LineHeightMultiplier = DefaultLineHeightMultiplier;
    }
}
```

Helper methods on `AppSettingsService`:
- `ToggleLanguage()` → flips `Khmer` ↔ `English` and calls `Save()`.
- `CycleTheme()` → rotates `System` → `Dark` → `Light` → `System` and calls `Save()`.
- `ResolveElementTheme()` → maps `AppThemeMode` to `ElementTheme.Default` / `Dark` / `Light`.

## 2. Instant Bilingual Localization (`Services/LocalizationService.cs`)

Use a lightweight case-insensitive key dictionary returning `(string Km, string En)` tuples
(Khmer primary default, English secondary) exposed via `_state.T("Key")`:

```csharp
public static class LocalizationService
{
    private static readonly Dictionary<string, (string Km, string En)> Strings =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["LangToggle"] = ("ខ្មែរ", "EN"),
            ["Settings"] = ("ការកំណត់", "Settings"),
            ["Shortcuts"] = ("ផ្លូវកាត់ក្តារចុច", "Keyboard Shortcuts"),
            ["Theme"] = ("ស្បែកកម្មវិធី", "App Theme"),
            ["Apply"] = ("អនុវត្ត", "Apply"),
            ["Cancel"] = ("បោះបង់", "Cancel"),
            ["Close"] = ("បិទ", "Close"),
            ["HintRefresh"] = ("ផ្ទុកឡើងវិញ", "Refresh"),
            ["HintTabs"] = ("ប្តូរទំព័រ", "Switch Views"),
            ["HintSettings"] = ("ការកំណត់", "Settings"),
            ["HintShortcuts"] = ("ផ្លូវកាត់", "Shortcuts"),
            ["HintHints"] = ("លាក់របារ", "Hide Bar")
        };

    public static string Get(string key, AppLanguage lang)
        => Strings.TryGetValue(key, out var pair)
            ? (lang == AppLanguage.Khmer ? pair.Km : pair.En)
            : key;
}
```

## 3. Accessibility & `AutomationId` Conventions

Assign stable `AutomationProperties` across every shell control, page header, input, button, and modal:

| Element | Required Properties |
| --- | --- |
| Shell chrome | `ShellCommandBar`, `MainNavView`, `ShortcutHintsBar`, `LangToggleButton`, `ThemeToggleButton`, `HideHintsBarButton` |
| Navigation items | `Nav<Page>Item`, `NavShortcutsItem`, `NavSettingsItem` |
| Page titles | `<Page>HeaderTitle` (used to verify page transitions and language toggles) |
| Form controls & CTAs | `<Page><ControlName>` + descriptive `AutomationProperties.Name` |
| Settings modal | `SettingsDialog`, `SettingsSelectorBar`, `SettingsModalCloseButton`, `SettingsLanguageCombo`, `SettingsThemeCombo`, `SettingsHintsBarToggle`, `TypographyPreviewText`, `TypographySummaryText`, `ResetTypographyButton` |
| Shortcuts modal | `ShortcutsDialog`, `ShortcutsModalCloseButton` |
| Decorative icons | `AutomationProperties.AccessibilityView="Raw"` |
| Dynamic status / progress | `AutomationProperties.LiveSetting="Polite"` |

## 4. Live COM UIA3 Smoke Test Checklist

Validate every built app with a live Windows UI Automation (COM UIA3) script (or `winapp ui inspect`):

1. **Launch & Top-Level Window**: Process stays alive, `MainWindowHandle != 0`, UIA3 tree attaches (`Descendants > 10`).
2. **Shell Chrome**: `MainNavView`, `ShellCommandBar`, `ShortcutHintsBar`, `LangToggleButton`, `ThemeToggleButton` all exist.
3. **Navigation**: Invoking each `Nav<Page>Item` displays non-empty `<Page>HeaderTitle`.
4. **Bilingual Toggle**: Invoking `LangToggleButton` twice changes the active page header text and restores the exact original string.
5. **Theme Cycle**: Invoking `ThemeToggleButton` 3 times cycles `System → Dark → Light → System` without crash.
6. **Settings Modal & Typography Defaults**: Invoking `NavSettingsItem` opens `SettingsSelectorBar`, confirms `TypographySummaryText` matches `Primary: Segoe UI`, `Khmer: AgentosUI`, `Size: 11`, `Line Height: 1.25`, and dismisses via `SettingsModalCloseButton`.
7. **Shortcuts Modal**: Invoking `NavShortcutsItem` opens the dialog and dismisses cleanly via `ShortcutsModalCloseButton`.
8. **Responsive Compact Resize**: `MoveWindow(hwnd, 80, 60, 500, 720, true)` then back to `1240 × 800` keeps the active page header visible with zero crash.
