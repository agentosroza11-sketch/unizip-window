---
name: unifus-ui-design
description: >-
  Replicate the Unifus native Windows 11 WinUI 3 UI design system in a new C# / XAML
  Windows App SDK application. Use when scaffolding a new WinUI 3 app shell, styling
  App.xaml typography and Fluent surfaces, building adaptive pages, adding a custom Mica
  title bar with CommandBar, adding the bottom Shortcut Hints Bar, implementing rounded
  ContentDialog modals (Settings with SelectorBar + live Typography, Keyboard Shortcuts,
  Destructive Confirm), wiring instant Khmer/English bilingual switching and System/Dark/Light
  theming, or running live COM UIA3 UI verification.
---

# Unifus WinUI 3 UI Design System

Build new **C# + WinUI 3 (Windows App SDK)** desktop apps that match the exact visual
language, layout rhythm, typography, responsiveness, and interaction architecture of Unifus.

## Core Design Principles

1. **Pure Native WinUI 3 Fluent Design (No Custom Color Palettes)**
   - Use `MicaBackdrop` on the root `Window` and exclusively native WinUI 3 `ThemeResource`
     brushes (`CardBackgroundFillColorDefaultBrush`, `CardStrokeColorDefaultBrush`,
     `TextFillColorPrimaryBrush`, `TextFillColorSecondaryBrush`, `SubtleFillColorSecondaryBrush`,
     `ControlFillColorDefaultBrush`, `ControlStrokeColorDefaultBrush`,
     `DividerStrokeColorDefaultBrush`, `AccentTextFillColorPrimaryBrush`,
     `SystemFillColorCriticalBrush`).
   - Support **System / Dark / Light** theme modes with live `AppWindow.TitleBar` caption button
     synchronization and `UISettings.ColorValuesChanged` tracking. Never invent custom color
     palette overrides.
2. **Compact Bilingual Typography Scale (`1.25x` Line Height)**
   - Default composite font: **`Segoe UI, AgentosUI`** (mono: **`Consolas, AgentosUI`**).
   - Default base size: **`11`** (`LineHeight = 13.75`, `LineStackingStrategy = MaxHeight`).
   - Semantic scale computed from base size `S` and multiplier `M` (default `1.25`):
     - Caption: `max(9, S - 1)` (`10` / `12.5`)
     - Body / FieldLabel / Subtitle / Mono: `S` (`11` / `13.75`)
     - SectionTitle: `S + 2` (`13` / `16.25`, SemiBold)
     - PageTitle: `S + 7` (`18` / `22.5`, SemiBold)
   - Users can customize Primary Font, Khmer Font, Font Size (`8..24`), and Line Height
     (`1.0..2.2`) live in Settings with instant preview and one-click reset.
3. **Flat Surface Hierarchy (Zero Double-Card Nesting)**
   - Group form sections inside `AppSurfaceStyle` (`CornerRadius="8"`, `Padding="16"`, 1px border).
   - **Never nest** a card `Border` inside another card `Border`:
     - Inline highlight strips inside a card use `SubtleFillColorSecondaryBrush` + `CornerRadius="6"` (no border).
     - Top-level `Expander` controls sit directly in the page `StackPanel`, never wrapped in a card.
     - Repeated list/catalog rows (`AppSettingsRowStyle`) stack directly under a section heading inside a plain `StackPanel`, never inside an outer card.
4. **Native Window Shell + Floating Shortcut Hints Bar**
   - `ExtendsContentIntoTitleBar = true` with a **44px** custom header (`Padding="14,0,144,0"`),
     18x18 icon, 13px SemiBold app title, adaptive caption subtitle, and a right-aligned stock
     `CommandBar` (`Background="Transparent"`).
   - Adaptive `NavigationView` (`PaneDisplayMode="Auto"`, Compact `640`, Expanded `1008`,
     `OpenPaneLength="232"`, `IsBackButtonVisible="Collapsed"`, `IsSettingsVisible="False"`).
   - **Settings** and **Keyboard Shortcuts** live in `NavigationView.FooterMenuItems` with
     `SelectsOnInvoked="False"` and open as rounded `ContentDialog` modals rather than pages.
   - Bottom row hosts a floating rounded theme-aware **Shortcut Hints Bar** (`CornerRadius="12"`,
     `Margin="10,4,10,8"`) displaying keycap chips and a dismiss `X` button, toggleable via
     `Ctrl+Shift+H` and Settings.
5. **Responsive & Accessible by Default**
   - Default window size **`1240 × 800`**; must remain clean down to **`500 × 720`**.
   - Every page uses `ScrollViewer` (`MaxWidth="980"`) with Wide (`>=840`) and Compact (`>=0`)
     `VisualStateManager` triggers that collapse padding (`24,16,24,24` → `12,12,12,16`) and
     stack 2- and 3-column form grids vertically.
   - Every interactive control gets `AutomationProperties.AutomationId` and
     `AutomationProperties.Name`; decorative icons use `AccessibilityView="Raw"`; live status
     readouts use `LiveSetting="Polite"`.

## Build Order for a New App

Follow these steps in order, reading the linked reference for copy-ready XAML and C# templates:

1. **Project & Resource Tokens** — Configure `App.xaml` semantic typography, implicit `TextBlock`
   style, corner radii (`OverlayCornerRadius=12`, `ControlCornerRadius=6`), and surface styles
   (`AppSurfaceStyle`, `AppSettingsRowStyle`, `AppBadgeStyle`, `AppKeycapStyle`), plus runtime
   `App.ApplyTypographyResources(...)` and crash logging.
   → Read [references/design-tokens-and-typography.md](./references/design-tokens-and-typography.md)
2. **Main Window Shell** — Build `MainWindow.xaml` / `.cs` with `MicaBackdrop`, 44px custom title
   bar, right-aligned `CommandBar`, adaptive `NavigationView`, bottom `ShortcutHintsBar`,
   title-bar caption color sync, dialog guard (`_isDialogOpen`), and global shortcuts
   (`F5`, `Ctrl+1..N`, `Ctrl+,`, `Ctrl+Shift+?`, `Ctrl+Shift+H`).
   → Read [references/window-shell-and-navigation.md](./references/window-shell-and-navigation.md)
3. **Content Pages** — Implement each `Page` with `WideState`/`CompactState` triggers (`840px`),
   `MaxWidth="980"` layout, header block, closable `InfoBar`, flat surface cards, standalone
   `Expander`, progress/action footer, `InitializeWithWindow` file pickers, and `Loaded`/`Unloaded`
   event cleanup.
   → Read [references/pages-and-responsive-layout.md](./references/pages-and-responsive-layout.md)
4. **Rounded Modals** — Add full-width header `ContentDialog` modals with right-pinned `X` close
   buttons: `SettingsDialog` (using native `SelectorBar`, Windows 11 settings rows, and live
   Typography preview), `ShortcutsDialog` (keycap groups), and `ConfirmDialog` (safe
   `DefaultButton="Close"`).
   → Read [references/modals-and-settings.md](./references/modals-and-settings.md)
5. **Localization, Settings Persistence & UI Verification** — Wire JSON settings in
   `%LOCALAPPDATA%\<AppName>\settings.json`, instant Khmer/English dictionary localization via
   `DispatcherQueue`, and verify with the live COM UIA3 automation suite.
   → Read [references/localization-theme-and-uia-tests.md](./references/localization-theme-and-uia-tests.md)

## Quick UI Review Checklist

Before considering a new app's UI complete, verify every item:

- [ ] `MicaBackdrop` enabled; no custom color palette picker or hardcoded hex surface colors.
- [ ] Default typography is `Segoe UI, AgentosUI`, size `11`, line-height multiplier `1.25` (`13.75`).
- [ ] No double-cards (no `Border` surface wrapping `Expander`, list item rows, or inner bordered cards).
- [ ] Title bar drag region excludes `CommandBar` and leaves `144px` right padding for system buttons; caption button foreground updates on Light/Dark/System change.
- [ ] `NavigationView` hides built-in Settings (`IsSettingsVisible="False"`) and opens Settings & Shortcuts as rounded `ContentDialog`s from `FooterMenuItems` (`SelectsOnInvoked="False"`).
- [ ] Bottom `ShortcutHintsBar` is visible by default, theme-synced, horizontally scrollable, and toggles with `Ctrl+Shift+H`.
- [ ] Every modal passes `XamlRoot` and `RequestedTheme`, has a right-pinned transparent `X` button, and is guarded against double-opening.
- [ ] All pages unsubscribe from `SettingsChanged` and app events in `Unloaded`.
- [ ] App resizes cleanly to `500 × 720` and back to `1240 × 800`, passes instant bilingual toggle and 3-way theme cycle without crashes.
