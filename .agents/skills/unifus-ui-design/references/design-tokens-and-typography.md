# Design Tokens, Typography & Surfaces

This reference covers the exact `App.xaml` resource dictionary, `App.xaml.cs` runtime typography
updater, and visual surface rules used by the Unifus UI design system.

## 1. Project Settings Baseline (`<App>.csproj`)

Use unpackaged self-contained WinUI 3 targeting Windows 10 1809+ (`10.0.17763.0`) on .NET + Windows App SDK:

```xml
<PropertyGroup>
  <OutputType>WinExe</OutputType>
  <TargetFramework>net10.0-windows10.0.26100.0</TargetFramework>
  <TargetPlatformMinVersion>10.0.17763.0</TargetPlatformMinVersion>
  <UseWinUI>true</UseWinUI>
  <WinUISDKReferences>false</WinUISDKReferences>
  <WindowsPackageType>None</WindowsPackageType>
  <WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>
  <EnableMsixTooling>true</EnableMsixTooling>
  <ImplicitUsings>enable</ImplicitUsings>
  <Nullable>enable</Nullable>
</PropertyGroup>
```

## 2. `App.xaml` Resource Dictionary Template

Replace `App` prefix with your app's prefix (e.g., `MyAppPageTitleStyle` or keep `AppPageTitleStyle`).

```xml
<Application.Resources>
    <ResourceDictionary>
        <ResourceDictionary.MergedDictionaries>
            <XamlControlsResources xmlns="using:Microsoft.UI.Xaml.Controls" />
        </ResourceDictionary.MergedDictionaries>

        <!-- Default Typography: Primary = Segoe UI, Khmer = AgentosUI, Size = 11, LineHeight = 1.25x (13.75) -->
        <FontFamily x:Key="ContentControlThemeFontFamily">Segoe UI, AgentosUI</FontFamily>
        <FontFamily x:Key="AppDefaultFontFamily">Segoe UI, AgentosUI</FontFamily>
        <FontFamily x:Key="AppMonoFontFamily">Consolas, AgentosUI</FontFamily>

        <x:Double x:Key="ControlContentThemeFontSize">11</x:Double>
        <x:Double x:Key="AppBodyFontSize">11</x:Double>
        <x:Double x:Key="AppBodyLineHeight">13.75</x:Double>
        <x:Double x:Key="AppCaptionFontSize">10</x:Double>
        <x:Double x:Key="AppCaptionLineHeight">12.5</x:Double>
        <x:Double x:Key="AppSectionTitleFontSize">13</x:Double>
        <x:Double x:Key="AppSectionTitleLineHeight">16.25</x:Double>
        <x:Double x:Key="AppPageTitleFontSize">18</x:Double>
        <x:Double x:Key="AppPageTitleLineHeight">22.5</x:Double>

        <!-- Global Corner Radii -->
        <CornerRadius x:Key="OverlayCornerRadius">12</CornerRadius>
        <CornerRadius x:Key="ControlCornerRadius">6</CornerRadius>

        <!-- Implicit Default TextBlock Typography -->
        <Style TargetType="TextBlock">
            <Setter Property="FontFamily" Value="{StaticResource AppDefaultFontFamily}" />
            <Setter Property="FontSize" Value="11" />
            <Setter Property="LineHeight" Value="13.75" />
            <Setter Property="LineStackingStrategy" Value="MaxHeight" />
        </Style>

        <!-- Semantic Typography Styles -->
        <Style x:Key="AppPageTitleStyle" TargetType="TextBlock">
            <Setter Property="FontFamily" Value="{StaticResource AppDefaultFontFamily}" />
            <Setter Property="FontSize" Value="18" />
            <Setter Property="LineHeight" Value="22.5" />
            <Setter Property="LineStackingStrategy" Value="MaxHeight" />
            <Setter Property="FontWeight" Value="SemiBold" />
            <Setter Property="Foreground" Value="{ThemeResource TextFillColorPrimaryBrush}" />
        </Style>

        <Style x:Key="AppSubtitleStyle" TargetType="TextBlock">
            <Setter Property="FontFamily" Value="{StaticResource AppDefaultFontFamily}" />
            <Setter Property="FontSize" Value="11" />
            <Setter Property="LineHeight" Value="13.75" />
            <Setter Property="LineStackingStrategy" Value="MaxHeight" />
            <Setter Property="Foreground" Value="{ThemeResource TextFillColorSecondaryBrush}" />
            <Setter Property="TextWrapping" Value="Wrap" />
        </Style>

        <Style x:Key="AppSectionTitleStyle" TargetType="TextBlock">
            <Setter Property="FontFamily" Value="{StaticResource AppDefaultFontFamily}" />
            <Setter Property="FontSize" Value="13" />
            <Setter Property="LineHeight" Value="16.25" />
            <Setter Property="LineStackingStrategy" Value="MaxHeight" />
            <Setter Property="FontWeight" Value="SemiBold" />
            <Setter Property="Foreground" Value="{ThemeResource TextFillColorPrimaryBrush}" />
        </Style>

        <Style x:Key="AppFieldLabelStyle" TargetType="TextBlock">
            <Setter Property="FontFamily" Value="{StaticResource AppDefaultFontFamily}" />
            <Setter Property="FontSize" Value="11" />
            <Setter Property="LineHeight" Value="13.75" />
            <Setter Property="LineStackingStrategy" Value="MaxHeight" />
            <Setter Property="Foreground" Value="{ThemeResource TextFillColorSecondaryBrush}" />
        </Style>

        <Style x:Key="AppCaptionStyle" TargetType="TextBlock">
            <Setter Property="FontFamily" Value="{StaticResource AppDefaultFontFamily}" />
            <Setter Property="FontSize" Value="10" />
            <Setter Property="LineHeight" Value="12.5" />
            <Setter Property="LineStackingStrategy" Value="MaxHeight" />
            <Setter Property="Foreground" Value="{ThemeResource TextFillColorSecondaryBrush}" />
        </Style>

        <Style x:Key="AppMonoStyle" TargetType="TextBlock">
            <Setter Property="FontFamily" Value="{StaticResource AppMonoFontFamily}" />
            <Setter Property="FontSize" Value="11" />
            <Setter Property="LineHeight" Value="13.75" />
            <Setter Property="LineStackingStrategy" Value="MaxHeight" />
        </Style>

        <!-- Primary Form / Panel Surface (NEVER nest inside another surface Border) -->
        <Style x:Key="AppSurfaceStyle" TargetType="Border">
            <Setter Property="Background" Value="{ThemeResource CardBackgroundFillColorDefaultBrush}" />
            <Setter Property="BorderBrush" Value="{ThemeResource CardStrokeColorDefaultBrush}" />
            <Setter Property="BorderThickness" Value="1" />
            <Setter Property="CornerRadius" Value="8" />
            <Setter Property="Padding" Value="16" />
        </Style>

        <!-- Inline Status Badge -->
        <Style x:Key="AppBadgeStyle" TargetType="Border">
            <Setter Property="Background" Value="{ThemeResource SubtleFillColorSecondaryBrush}" />
            <Setter Property="BorderBrush" Value="{ThemeResource CardStrokeColorDefaultBrush}" />
            <Setter Property="BorderThickness" Value="1" />
            <Setter Property="CornerRadius" Value="4" />
            <Setter Property="Padding" Value="6,2" />
        </Style>

        <!-- Theme-Aware Keycap Chip (Hints Bar & Shortcuts Modal) -->
        <Style x:Key="AppKeycapStyle" TargetType="Border">
            <Setter Property="Background" Value="{ThemeResource ControlFillColorDefaultBrush}" />
            <Setter Property="BorderBrush" Value="{ThemeResource ControlStrokeColorDefaultBrush}" />
            <Setter Property="BorderThickness" Value="1" />
            <Setter Property="CornerRadius" Value="6" />
            <Setter Property="Padding" Value="8,3" />
            <Setter Property="VerticalAlignment" Value="Center" />
        </Style>

        <!-- Windows 11 Settings / Catalog Item Row -->
        <Style x:Key="AppSettingsRowStyle" TargetType="Border">
            <Setter Property="Background" Value="{ThemeResource CardBackgroundFillColorDefaultBrush}" />
            <Setter Property="BorderBrush" Value="{ThemeResource CardStrokeColorDefaultBrush}" />
            <Setter Property="BorderThickness" Value="1" />
            <Setter Property="CornerRadius" Value="6" />
            <Setter Property="Padding" Value="14,10" />
        </Style>
    </ResourceDictionary>
</Application.Resources>
```

## 3. Runtime Typography Propagation (`App.xaml.cs`)

Call `ApplyTypographyResources(...)` before creating `MainWindow` in `OnLaunched` and whenever
settings change. Also mirror `FontFamily` and `FontSize` onto `MainNavView` inside `MainWindow`
so navigation items reflect updated sizes immediately.

```csharp
public static void ApplyTypographyResources(AppSettings settings)
{
    settings.NormalizeTypography();
    var fontFamily = new FontFamily(settings.BuildFontFamilyString());
    var res = Current.Resources;

    res["ContentControlThemeFontFamily"] = fontFamily;
    res["AppDefaultFontFamily"] = fontFamily;
    res["ControlContentThemeFontSize"] = settings.FontSize;
    res["AppBodyFontSize"] = settings.FontSize;
    res["AppBodyLineHeight"] = settings.GetComputedLineHeight();
    res["AppCaptionFontSize"] = Math.Max(9.0, settings.FontSize - 1.0);
    res["AppCaptionLineHeight"] = settings.GetComputedLineHeight(Math.Max(9.0, settings.FontSize - 1.0));
    res["AppSectionTitleFontSize"] = settings.FontSize + 2.0;
    res["AppSectionTitleLineHeight"] = settings.GetComputedLineHeight(settings.FontSize + 2.0);
    res["AppPageTitleFontSize"] = settings.FontSize + 7.0;
    res["AppPageTitleLineHeight"] = settings.GetComputedLineHeight(settings.FontSize + 7.0);
}
```

Also attach `UnhandledException` in `App()` to append timestamped crash logs to
`%LOCALAPPDATA%\<AppName>\crash.log`.

## 4. Brush & Spacing Tokens Reference

| Role | Token / Value |
| --- | --- |
| Window backdrop | `<MicaBackdrop />` |
| Primary card fill / border | `CardBackgroundFillColorDefaultBrush` / `CardStrokeColorDefaultBrush` |
| Inline highlight strip inside card | `SubtleFillColorSecondaryBrush`, `CornerRadius="6"`, `Padding="10,8"` (no border) |
| Keycap chip fill / border | `ControlFillColorDefaultBrush` / `ControlStrokeColorDefaultBrush` |
| Horizontal section divider | `<Border Height="1" Background="{ThemeResource DividerStrokeColorDefaultBrush}" />` |
| Primary / Secondary text | `TextFillColorPrimaryBrush` / `TextFillColorSecondaryBrush` |
| Accent / Hash / Highlight text | `AccentTextFillColorPrimaryBrush` |
| Critical warning icon | `SystemFillColorCriticalBrush` |
| Primary CTA button | `Style="{StaticResource AccentButtonStyle}"` |
| Progress bar geometry | `Height="6" CornerRadius="3"` |
| Section vertical spacing | `StackPanel Spacing="16"` (or `18` for catalog pages) |
| Intra-card spacing | `StackPanel Spacing="10"` or `"12"`, field label-to-input `Spacing="4"` |
| Multi-column form gutters | `ColumnSpacing="12" RowSpacing="10"` |

## 5. Anti-Double-Card Rules (Strict)

- **Do NOT** put an `Expander` inside an `AppSurfaceStyle` border — WinUI 3 `Expander` already
  renders its own card chrome.
- **Do NOT** wrap a list of `AppSettingsRowStyle` item cards inside an `AppSurfaceStyle` border —
  use a plain `<StackPanel Spacing="8">` with a title header and `<StackPanel Spacing="6">` for rows.
- **Do NOT** put bordered sub-cards inside a card — use a borderless `Grid` with
  `Background="{ThemeResource SubtleFillColorSecondaryBrush}" CornerRadius="6"` or a 1px
  `DividerStrokeColorDefaultBrush` separator.
- **Do NOT** hardcode dark/light hex colors in XAML; every brush must come from `{ThemeResource ...}`.
