# Rounded Modals, Settings & Shortcuts Dialogs

All secondary workflows (Settings, Keyboard Shortcuts, Destructive Confirmations, Option Editors)
use native WinUI 3 `ContentDialog` with a consistent header, right-pinned `X` close button,
and theme inheritance.

## 1. Universal Modal Header Pattern

Every modal overrides `ContentDialogMaxWidth` (typically `500`–`640`) and places a full-width
2-column header at the top (`ColumnDefinitions="*,Auto"`):

```xml
<Grid ColumnDefinitions="*,Auto" HorizontalAlignment="Stretch">
    <StackPanel Orientation="Horizontal" Spacing="8" VerticalAlignment="Center">
        <FontIcon Glyph="&#xE713;" FontSize="15" />
        <TextBlock x:Name="DialogTitleText" Text="Modal Title" Style="{StaticResource AppSectionTitleStyle}" FontSize="15" VerticalAlignment="Center" />
    </StackPanel>
    <Button
        x:Name="ModalCloseButton"
        Grid.Column="1"
        HorizontalAlignment="Right"
        VerticalAlignment="Center"
        Background="Transparent"
        BorderThickness="0"
        CornerRadius="6"
        Padding="8,6"
        Click="ModalCloseButton_Click"
        AutomationProperties.AutomationId="ModalCloseButton"
        AutomationProperties.Name="Close dialog">
        <FontIcon Glyph="&#xE8BB;" FontSize="12" />
    </Button>
</Grid>
```

Code-behind handler: `private void ModalCloseButton_Click(object sender, RoutedEventArgs e) => Hide();`

Always invoke dialogs with `XamlRoot` and `RequestedTheme`:
```csharp
var dialog = new MyDialog(...)
{
    XamlRoot = XamlRoot,
    RequestedTheme = App.MainWindowInstance?.CurrentRequestedTheme ?? ElementTheme.Default
};
await dialog.ShowAsync();
```

## 2. Settings Dialog Pattern (`SelectorBar` + Settings Rows + Live Typography)

- `CornerRadius="8"`, `ContentDialogMaxWidth="640"`, `DefaultButton="Primary"`,
  `PrimaryButtonText="Apply"`, `CloseButtonText="Cancel"`.
- Root container: `Grid RowDefinitions="Auto,Auto,*" RowSpacing="12" MinWidth="500" MaxHeight="560"`.
  - Row 0: Universal Modal Header (`Glyph="&#xE713;"`).
  - Row 1: Native WinUI 3 `<SelectorBar x:Name="SettingsSelectorBar">` with icon tabs:
    - Appearance (`&#xE790;`, `IsSelected="True"`)
    - Domain Settings (domain glyph)
    - About (`&#xE946;`)
  - Row 2: `<ScrollViewer VerticalScrollBarVisibility="Auto" Padding="0,0,6,0">` toggling
    `Visibility` on each section `StackPanel`.

### Windows 11 Settings Row Anatomy
```xml
<Border Style="{StaticResource AppSettingsRowStyle}">
    <Grid ColumnDefinitions="Auto,*,Auto" ColumnSpacing="12">
        <FontIcon Grid.Column="0" Glyph="&#xE793;" FontSize="15" VerticalAlignment="Center" />
        <StackPanel Grid.Column="1" VerticalAlignment="Center" Spacing="2">
            <TextBlock Text="App Theme" FontWeight="SemiBold" />
            <TextBlock Text="Native Windows 11 / WinUI 3 theme" Style="{StaticResource AppCaptionStyle}" />
        </StackPanel>
        <ComboBox Grid.Column="2" MinWidth="170" VerticalAlignment="Center" ... />
    </Grid>
</Border>
```
For toggle rows, omit the `On`/`Off` text labels so the switch aligns cleanly on the right:
```xml
<ToggleSwitch Grid.Column="2" OnContent="" OffContent="" MinWidth="0" VerticalAlignment="Center" />
```

### Live Typography Section (Inside Appearance Tab)
Place a section heading (`AppSectionTitleStyle`, `Margin="2,8,0,0"`) followed by one
`AppSettingsRowStyle` border containing:
1. 2×2 `Grid` (`ColumnDefinitions="*,*"`, `ColumnSpacing="10"`, `RowSpacing="8"`):
   - **Primary Font**: Editable `ComboBox` (`Segoe UI`, `Segoe UI Variable Text`, `AgentosUI`)
   - **Khmer Font**: Editable `ComboBox` (`AgentosUI`, `Khmer OS Siemreap`, `Khmer OS Battambang`, `Khmer UI`)
   - **Font Size**: `NumberBox` (`Value="11"`, `Minimum="8"`, `Maximum="24"`, `SmallChange="1"`, `SpinButtonPlacementMode="Compact"`)
   - **Line Height**: `NumberBox` (`Value="1.25"`, `Minimum="1.0"`, `Maximum="2.2"`, `SmallChange="0.05"`, `SpinButtonPlacementMode="Compact"`)
2. 1px divider (`DividerStrokeColorDefaultBrush`).
3. **Inline Live Preview** (no nested card border):
   - `TypographyPreviewText` (bound dynamically to `new FontFamily(...)`, `FontSize`, `LineHeight`)
   - `TypographySummaryText` (`Primary: {primary} • Khmer: {khmer} • Size: {size:0.#} • Line Height: {mult:0.##} ({lineHeight:0.##}px)`)
4. **Reset Defaults Button**: restores `Segoe UI + AgentosUI, 11, 1.25` and refreshes preview.

### Live Preview Rules Inside `SettingsDialog.xaml.cs`
- Guard initialization with `private bool _initializing = true;` so initial control setup does not
  fire change handlers prematurely.
- Changing `LanguageCombo` calls `ApplyLocalizedText()` immediately inside the dialog.
- Changing `AppThemeCombo` updates the dialog's own `RequestedTheme` immediately for live preview.
- Changes only persist to `AppSettingsService.Save()` when `PrimaryButtonClick` (`Apply`) is pressed.

## 3. Keyboard Shortcuts Dialog Pattern

- `CornerRadius="8"`, `ContentDialogMaxWidth="500"`, `CloseButtonText="Close"` (no Primary button).
- `StackPanel Spacing="12" MinWidth="420"`.
- Group shortcuts into logical categories (`Navigation`, `Actions & View`):
  - Category label: `TextBlock Style="{StaticResource AppCaptionStyle}" FontWeight="SemiBold"`
  - Single `Border Style="{StaticResource AppSettingsRowStyle}" Padding="12,10"` containing a
    `Grid ColumnDefinitions="*,Auto" RowSpacing="8"` with action descriptions in Column 0 and
    keycap chips (`Border Style="{StaticResource AppKeycapStyle}"` + mono SemiBold `TextBlock`)
    in Column 1.

## 4. Destructive Confirmation Dialog Pattern

- `CornerRadius="12"`, `DefaultButton="Close"` (**never** default to the destructive action!).
- Header icon tinted with `Foreground="{ThemeResource SystemFillColorCriticalBrush}"` (`Glyph="&#xE7BA;"`).
- Inline `<InfoBar IsOpen="True" IsClosable="False" Severity="Warning" ... />`.
- Target summary box (`Border Style="{StaticResource AppSurfaceStyle}" Padding="12"`) showing
  exact item/resource details before proceeding.
- Only execute the destructive action when `await confirm.ShowAsync() == ContentDialogResult.Primary`.
