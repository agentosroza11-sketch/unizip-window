---
name: agentech-winui3-ui
description: Design and build modern C# + WinUI 3 desktop applications using the  / Agentech UI blueprint: Mica shell with rounded modals and right-side close button, sidebar Settings, WinUI 3 System/Dark/Light app theme syncing, 14 built-in color palettes, Khmer (default) & English localization, toggleable rounded shortcut hints bar, custom bundled Khmer+Nerd Font, Windows 11 File Explorer App Extensions (IExplorerCommand + Sparse Package MSIX), Agentech/AgentOS copyright metadata, and x64/ARM64 Inno Setup + GitHub Actions auto-release packaging.
---

# WinUI 3 UI Blueprint Skill

Use this skill when creating a new **C# + WinUI 3** desktop app or adding new UI screens, dialogs, themes, shortcuts, localization, or Windows 11 integrations following the ** / Agentech** design standard.

---

## 1. Core Design Principles

1. **Native WinUI 3 + Fluent Design First:**
   - Use `MicaBackdrop`, `ExtendsContentIntoTitleBar = true`, `TabView`, `ContentDialog`, `InfoBar`, `Flyout`, and `{ThemeResource}` brushes everywhere.
   - Never hardcode light-only or dark-only colors on app chrome (title bar, hints bar, pane headers, sidebars, dialogs).
2. **Rounded Modern Modals with Right-Side `×` Close Button:**
   - Every `ContentDialog` uses `CornerRadius="16"` and `<CornerRadius x:Key="OverlayCornerRadius">16</CornerRadius>`.
   - Provide a custom `<ContentDialog.Title>` 2-column `Grid` (`*` for the title `TextBlock`, `Auto` for a transparent rounded `×` `Button` calling `Hide()`).
3. **Bilingual by Default — Khmer (`km`) Primary, English (`en`) Secondary:**
   - Default `AppLanguage` to `AppLanguage.Khmer` with instant 1-click switching (`ខ្មែរ` / `EN`) in both the top bar and the Settings sidebar footer.
   - Persist language, app theme, fonts, and color palette in `%LOCALAPPDATA%\<AppName>\settings.json`.
4. **Accessibility & Responsiveness (`winui-app` + `pr-accessibility`):**
   - Set localized `AutomationProperties.Name` on every icon-only button (`ProfileMenuButton`, `ThemeToggleButton`, `ShortcutsButton`, `SettingsButton`, `ModalCloseButton`, `HideHintsBarButton`, pane close buttons).
   - Use `VisualStateManager` `AdaptiveTrigger` breakpoints (`WideState >= 760px`, `CompactState < 760px`) so narrow windows hide nonessential labels and secondary hint items cleanly.

---

## 2. Shell & Windowing Pattern

- **Default Window Size & Icon:**
  ```csharp
  ExtendsContentIntoTitleBar = true;
  SetTitleBar(TitleBarDragRegion);
  AppWindow.Resize(new Windows.Graphics.SizeInt32(1200, 760));
  string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", ".ico");
  if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
  ```
- **Multi-Pane Grid in One Tab (`Rows × Cols`):**
  - Wrap each tab's content in a `TerminalPaneGrid` supporting `1×1` up to `4×4` panes, with a `Grid` dropdown flyout offering presets (`1×1`, `1×2`, `2×1`, `2×2`, `2×3`, `3×3`) plus custom `Rows`/`Cols` `NumberBox` inputs.
  - Highlight the active pane with a `1.5px` accent border and show a compact `24px` pane header + close button only when `paneCount > 1`.

---

## 3. WinUI 3 App Theme Sync (`System Default` / `Dark` / `Light`)

Always support three modes (`AppThemeMode.System`, `AppThemeMode.Dark`, `AppThemeMode.Light`) and propagate `RequestedTheme` to **all** popup/overlay surfaces (which do not always inherit from `WindowRootGrid` automatically):

1. Set `WindowRootGrid.RequestedTheme`, `ShortcutHintsBar.RequestedTheme`, and `Flyout.Content.RequestedTheme`.
2. When opening any `ContentDialog` (`SettingsDialog`, `ShortcutsDialog`), explicitly pass:
   ```csharp
   var dialog = new SettingsDialog(_renderOptions)
   {
       XamlRoot = Content.XamlRoot,
       RequestedTheme = WindowRootGrid.RequestedTheme
   };
   ```
3. Inside `SettingsDialog`, update `this.RequestedTheme` immediately when `AppThemeCombo` changes so the dialog live-previews Light/Dark before clicking **Apply**.
4. Sync `AppWindow.TitleBar` caption button foreground/hover/pressed colors for Light vs Dark, and subscribe to `UISettings.ColorValuesChanged` so `System Default` reacts live when Windows changes theme.
5. **Built-in Color Palettes (14 Themes):**
   - ` Dark`, `Angkor Night (Khmer Gold)`, `Catppuccin Mocha`, `Catppuccin Latte`, `Gruvbox Dark`, `Tokyo Night`, `Rosé Pine`, `Dracula`, `Nord`, `One Dark`, `Night Owl`, `Solarized Dark`, `Solarized Light`, ` Light`.

---

## 4. Rounded Sidebar Settings Modal Blueprint

Structure `SettingsDialog.xaml` as a 2-column `Grid` (`180px` left sidebar + `*` right content area):

- **Left Sidebar (`CornerRadius="12"`):**
  - Navigation `ListView` items: **Appearance**, **Fonts & Khmer**, **Oh My Posh** (or app-specific integrations), **Editor / Tools**, **About**.
  - Footer **Language Switcher Button** (`ភាសា៖ ខ្មែរ` / `Lang: English`) synced with the Appearance language `ComboBox`.
- **Right Content Area:**
  - **Appearance:** Language selector, App Theme (`System Default`/`Dark`/`Light`), Terminal/Editor Color Theme with live 8-dot ANSI swatch preview card, Cursor Style.
  - **Fonts & Khmer:** Primary Monospace/Nerd Font, Khmer Fallback Font (defaulting to bundled `Mono-Khmer.ttf` / `AgentosUI`), Font Size, Khmer Line Height (`1.45` default so stacked Coeng subscripts never clip), native `InfoBar` glyph coverage verification (`ក` `U+1780`, Coeng `្` `U+17D2`, `ែ` `U+17C2`, `០` `U+17E0`), and live Khmer sample preview.
  - **About:** App version, architecture summary, and Copyright card.

---

## 5. Keyboard Shortcuts & Rounded Shortcut Hints Bar

- **Bottom Rounded Hints Bar (`CornerRadius="10"`, `Margin="6,2,6,6"`):**
  - Uses `{ThemeResource LayerFillColorDefaultBrush}`, `{ThemeResource CardStrokeColorDefaultBrush}`, `{ThemeResource TextFillColorSecondaryBrush}`, and `{ThemeResource AccentTextFillColorPrimaryBrush}` so it switches cleanly with Light/Dark themes.
  - Includes a right-side `×` button (`HideHintsBarButton`) and toggles with **`Ctrl + Shift + H`**.
- **Standard Non-Colliding Shortcut Map:**
  - Use `Ctrl + Shift + <Key>` for app-level commands so `Ctrl + <Key>` remains free for terminal/TUI apps (`unino`, `vim`, `Ctrl+C`):
    - `Ctrl+Shift+T` / `W` — New / Close Tab
    - `Ctrl+Tab` / `Ctrl+Shift+Tab` — Next / Previous Tab
    - `Ctrl+Shift+G` — Grid Layout Picker; `Ctrl+Shift+D/E` — Split `1×2` / `2×1`; `Ctrl+Shift+1/2` — `1×1` / `2×2`
    - `Ctrl+Shift+C/V` — Copy / Paste UTF-8 & Khmer
    - `Ctrl++` / `-` / `0` — Zoom Font In / Out / Reset
    - `Ctrl+Shift+N` — Launch `unino` Khmer editor
    - `Ctrl+Shift+H` — Toggle Shortcut Hints Bar
    - `Ctrl+,` — Open Settings
    - `Ctrl+Shift+?` — Open Shortcuts Cheat Sheet Modal (`ShortcutsDialog`)

---

## 6. Windows 11 App Extensions (File Explorer Context Menu)

To appear in **Windows 11 Settings → App extensions** AND the main right-click context menu:

1. **CLI `--cwd "<dir>"` Support:** Parse `--cwd` (or bare folder path) in `App.xaml.cs` and pass it into `MainWindow` → `TerminalView` → `ConPtySession.Start(..., workingDirectory)`.
2. **Native COM `IExplorerCommand` DLL (`src/.ShellExtension/`):**
   - Implement `IExplorerCommand` (`GetTitle`, `GetIcon`, `GetToolTip`, `GetCanonicalName`, `GetState`, `Invoke`, `GetFlags`) + `IClassFactory` + `DllGetClassObject` + `DllCanUnloadNow`.
   - Compile natively for both `x64` and `arm64` (`clang++` with `-static-libgcc -static-libstdc++` or MSVC `cl.exe /MT /LD`).
3. **Sparse Package (`AppxManifest.xml` → `.msix`):**
   - Declare `<uap10:AllowExternalContent>true</uap10:AllowExternalContent>`, `<desktop4:Extension Category="windows.fileExplorerContextMenus">` (`Directory` and `Directory\Background`), and `<com:Extension Category="windows.comServer">`.
   - Pack with `makeappx.exe pack /d <stage> /p <out>.msix /o /nv`, sign with `signtool.exe`, and register via `Add-AppxPackage -Path <msix> -ExternalLocation <installDir>`.
   - Auto-trust the signing `.cer` in `Cert:\LocalMachine\Root` and `Cert:\LocalMachine\TrustedPeople` during elevated install, and unregister via `Remove-AppxPackage` on uninstall.
4. **Classic Fallback Registry Menu:** Also write `HKCU\Software\Classes\Directory\shell\<App>` and `Directory\Background\shell\<App>` (with `uninsdeletekey`) so right-click works even without a certificate.

---

## 7. Copyright & Branding Standard

Apply consistently across every project, modal, and installer:

- **`.csproj` metadata:**
  ```xml
  <Product></Product>
  <Version>1.1.0</Version>
  <Company>agentech</Company>
  <Authors>agentos</Authors>
  <Copyright>Copyright © by agentech — Developed by agentos</Copyright>
  ```
- **Settings → About card:**
  - Khmer: `រក្សាសិទ្ធិ © ដោយ agentech` / `អភិវឌ្ឍដោយ agentos`
  - English: `Copyright © by agentech` / `Developed by agentos`
- **Inno Setup (`[Setup]`):**
  - `AppPublisher=agentech (developed by agentos)`
  - `AppCopyright=Copyright © by agentech — Developed by agentos`

---

## 8. Packaging & CI Auto-Release Checklist

- Publish self-contained Release builds for both `win-x64` and `win-arm64` (`dotnet publish -c Release -r <rid> --self-contained true`).
- Bundle `Assets\.ico`, `Assets\.png`, and `Assets\Fonts\*.ttf`.
- Compile Inno Setup `.exe` installers (`-Setup-<ver>-win-x64.exe` & `win-arm64.exe`) + portable `.zip` archives.
- Automate builds & GitHub Releases in `.github/workflows/release.yml` on push to `main` or `v*` tags using `softprops/action-gh-release@v2`.
- After any WinUI 3 UI change: run `dotnet build`, `dotnet test`, and launch the app to verify a real, responsive top-level window.
