# Window Shell, NavigationView & Shortcut Hints Bar

This reference defines the exact `MainWindow` 3-row shell layout, custom Mica title bar,
adaptive `NavigationView`, floating bottom `ShortcutHintsBar`, caption button theme sync,
and global keyboard shortcuts.

## 1. Shell Grid Structure

`MainWindow` uses `<Window.SystemBackdrop><MicaBackdrop /></Window.SystemBackdrop>` and a
3-row root `Grid`:

| Row | Height | Content |
| --- | --- | --- |
| Row 0 | `44` | Custom title bar: left `TitleBarDragRegion` + right stock `CommandBar` |
| Row 1 | `*` | Adaptive `NavigationView` hosting `<Frame x:Name="ContentFrame" />` |
| Row 2 | `Auto` | Floating rounded `ShortcutHintsBar` (`CornerRadius="12"`, `Margin="10,4,10,8"`) |

## 2. Shell Adaptive Breakpoints (`VisualStateManager`)

| State | Trigger | Effects |
| --- | --- | --- |
| `WideState` | `MinWindowWidth="900"` | `TitleSubtitleText` Visible; `SecondaryHintsPanel` Visible; `ShellCommandBar.DefaultLabelPosition = Right` |
| `MediumState` | `MinWindowWidth="640"` | `TitleSubtitleText` Collapsed; `SecondaryHintsPanel` Visible; `ShellCommandBar.DefaultLabelPosition = Collapsed` |
| `CompactState` | `MinWindowWidth="0"` | `TitleSubtitleText` Collapsed; `SecondaryHintsPanel` Collapsed; `ShellCommandBar.DefaultLabelPosition = Collapsed` |

## 3. `MainWindow.xaml` Skeleton

```xml
<Window
    x:Class="MyApp.MainWindow"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    Title="MyApp">
    <Window.SystemBackdrop>
        <MicaBackdrop />
    </Window.SystemBackdrop>

    <Grid x:Name="WindowRootGrid" KeyDown="WindowRootGrid_KeyDown">
        <VisualStateManager.VisualStateGroups>
            <VisualStateGroup>
                <VisualState x:Name="WideState">
                    <VisualState.StateTriggers><AdaptiveTrigger MinWindowWidth="900" /></VisualState.StateTriggers>
                    <VisualState.Setters>
                        <Setter Target="TitleSubtitleText.Visibility" Value="Visible" />
                        <Setter Target="SecondaryHintsPanel.Visibility" Value="Visible" />
                        <Setter Target="ShellCommandBar.DefaultLabelPosition" Value="Right" />
                    </VisualState.Setters>
                </VisualState>
                <VisualState x:Name="MediumState">
                    <VisualState.StateTriggers><AdaptiveTrigger MinWindowWidth="640" /></VisualState.StateTriggers>
                    <VisualState.Setters>
                        <Setter Target="TitleSubtitleText.Visibility" Value="Collapsed" />
                        <Setter Target="SecondaryHintsPanel.Visibility" Value="Visible" />
                        <Setter Target="ShellCommandBar.DefaultLabelPosition" Value="Collapsed" />
                    </VisualState.Setters>
                </VisualState>
                <VisualState x:Name="CompactState">
                    <VisualState.StateTriggers><AdaptiveTrigger MinWindowWidth="0" /></VisualState.StateTriggers>
                    <VisualState.Setters>
                        <Setter Target="TitleSubtitleText.Visibility" Value="Collapsed" />
                        <Setter Target="SecondaryHintsPanel.Visibility" Value="Collapsed" />
                        <Setter Target="ShellCommandBar.DefaultLabelPosition" Value="Collapsed" />
                    </VisualState.Setters>
                </VisualState>
            </VisualStateGroup>
        </VisualStateManager.VisualStateGroups>

        <Grid.RowDefinitions>
            <RowDefinition Height="44" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <!-- Row 0: Native Mica Title Bar (leave 144px right padding for Win11 caption buttons) -->
        <Grid x:Name="TitleBarGrid" Grid.Row="0" Padding="14,0,144,0" ColumnDefinitions="*,Auto">
            <Grid x:Name="TitleBarDragRegion" Grid.Column="0" Background="Transparent">
                <StackPanel Orientation="Horizontal" Spacing="10" VerticalAlignment="Center">
                    <Image Source="Assets/AppIcon.png" Width="18" Height="18" AutomationProperties.AccessibilityView="Raw" />
                    <TextBlock Text="MyApp" FontSize="13" FontWeight="SemiBold" VerticalAlignment="Center" />
                    <TextBlock x:Name="TitleSubtitleText" Text="Tagline • Feature A • Feature B" Style="{StaticResource AppCaptionStyle}" VerticalAlignment="Center" />
                </StackPanel>
            </Grid>

            <CommandBar
                x:Name="ShellCommandBar"
                Grid.Column="1"
                Background="Transparent"
                DefaultLabelPosition="Right"
                OverflowButtonVisibility="Auto"
                VerticalAlignment="Center"
                AutomationProperties.AutomationId="ShellCommandBar"
                AutomationProperties.Name="Application quick actions">
                <!-- Primary quick actions: e.g. Refresh (&#xE72C;), Language (&#xF2B7;), Theme (&#xE793;) -->
                <AppBarButton x:Name="RefreshTopButton" Label="Refresh" Click="RefreshTopButton_Click" ToolTipService.ToolTip="Refresh (F5)" AutomationProperties.AutomationId="RefreshTopButton">
                    <AppBarButton.Icon><FontIcon Glyph="&#xE72C;" /></AppBarButton.Icon>
                </AppBarButton>
                <AppBarButton x:Name="LangToggleButton" Label="ខ្មែរ" Click="LangToggleButton_Click" ToolTipService.ToolTip="Switch Khmer / English" AutomationProperties.AutomationId="LangToggleButton">
                    <AppBarButton.Icon><FontIcon Glyph="&#xF2B7;" /></AppBarButton.Icon>
                </AppBarButton>
                <AppBarButton x:Name="ThemeToggleButton" Label="Theme" Click="ThemeToggleButton_Click" ToolTipService.ToolTip="Cycle Theme (System / Dark / Light)" AutomationProperties.AutomationId="ThemeToggleButton">
                    <AppBarButton.Icon><FontIcon x:Name="ThemeToggleIcon" Glyph="&#xE793;" /></AppBarButton.Icon>
                </AppBarButton>

                <CommandBar.SecondaryCommands>
                    <AppBarButton x:Name="ShortcutsButton" Label="Keyboard Shortcuts" Click="ShortcutsButton_Click" AutomationProperties.AutomationId="ShortcutsButton">
                        <AppBarButton.Icon><FontIcon Glyph="&#xE765;" /></AppBarButton.Icon>
                    </AppBarButton>
                    <AppBarButton x:Name="SettingsButton" Label="Settings" Click="SettingsButton_Click" AutomationProperties.AutomationId="SettingsButton">
                        <AppBarButton.Icon><FontIcon Glyph="&#xE713;" /></AppBarButton.Icon>
                    </AppBarButton>
                </CommandBar.SecondaryCommands>
            </CommandBar>
        </Grid>

        <!-- Row 1: Adaptive NavigationView -->
        <NavigationView
            x:Name="MainNavView"
            Grid.Row="1"
            PaneDisplayMode="Auto"
            CompactModeThresholdWidth="640"
            ExpandedModeThresholdWidth="1008"
            IsBackButtonVisible="Collapsed"
            IsSettingsVisible="False"
            OpenPaneLength="232"
            SelectionChanged="MainNavView_SelectionChanged"
            ItemInvoked="MainNavView_ItemInvoked"
            AutomationProperties.AutomationId="MainNavView"
            AutomationProperties.Name="Primary navigation">
            <NavigationView.MenuItems>
                <!-- Add your app pages here with Tag and AutomationId -->
                <NavigationViewItem x:Name="NavHomeItem" Tag="home" Content="Home" AutomationProperties.AutomationId="NavHomeItem">
                    <NavigationViewItem.Icon><FontIcon Glyph="&#xE80F;" /></NavigationViewItem.Icon>
                </NavigationViewItem>
            </NavigationView.MenuItems>

            <NavigationView.FooterMenuItems>
                <NavigationViewItem x:Name="NavShortcutsItem" Tag="shortcuts" SelectsOnInvoked="False" Content="Keyboard Shortcuts" AutomationProperties.AutomationId="NavShortcutsItem">
                    <NavigationViewItem.Icon><FontIcon Glyph="&#xE765;" /></NavigationViewItem.Icon>
                </NavigationViewItem>
                <NavigationViewItem x:Name="NavSettingsItem" Tag="settings" SelectsOnInvoked="False" Content="Settings" AutomationProperties.AutomationId="NavSettingsItem">
                    <NavigationViewItem.Icon><FontIcon Glyph="&#xE713;" /></NavigationViewItem.Icon>
                </NavigationViewItem>
            </NavigationView.FooterMenuItems>

            <Frame x:Name="ContentFrame" />
        </NavigationView>

        <!-- Row 2: Floating Rounded Shortcut Hints Bar -->
        <Border
            x:Name="ShortcutHintsBar"
            Grid.Row="2"
            Margin="10,4,10,8"
            Padding="12,6,8,6"
            CornerRadius="12"
            Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
            BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
            BorderThickness="1"
            AutomationProperties.AutomationId="ShortcutHintsBar"
            AutomationProperties.Name="Keyboard shortcut hints bar">
            <Grid ColumnDefinitions="*,Auto" ColumnSpacing="8">
                <ScrollViewer
                    Grid.Column="0"
                    HorizontalScrollMode="Auto"
                    HorizontalScrollBarVisibility="Hidden"
                    VerticalScrollMode="Disabled"
                    VerticalScrollBarVisibility="Disabled"
                    VerticalAlignment="Center">
                    <StackPanel Orientation="Horizontal" Spacing="16" VerticalAlignment="Center">
                        <!-- Primary hints (always visible) -->
                        <StackPanel Orientation="Horizontal" Spacing="7" VerticalAlignment="Center">
                            <Border Style="{StaticResource AppKeycapStyle}">
                                <TextBlock Text="F5" FontFamily="{StaticResource AppMonoFontFamily}" FontWeight="SemiBold" Foreground="{ThemeResource TextFillColorPrimaryBrush}" />
                            </Border>
                            <TextBlock x:Name="HintRefreshText" Text="Refresh" Foreground="{ThemeResource TextFillColorSecondaryBrush}" VerticalAlignment="Center" />
                        </StackPanel>

                        <StackPanel Orientation="Horizontal" Spacing="7" VerticalAlignment="Center">
                            <Border Style="{StaticResource AppKeycapStyle}">
                                <TextBlock Text="Ctrl+1..4" FontFamily="{StaticResource AppMonoFontFamily}" FontWeight="SemiBold" Foreground="{ThemeResource TextFillColorPrimaryBrush}" />
                            </Border>
                            <TextBlock x:Name="HintTabsText" Text="Switch Views" Foreground="{ThemeResource TextFillColorSecondaryBrush}" VerticalAlignment="Center" />
                        </StackPanel>

                        <!-- Secondary hints (collapsed below 640px) -->
                        <StackPanel x:Name="SecondaryHintsPanel" Orientation="Horizontal" Spacing="16" VerticalAlignment="Center">
                            <StackPanel Orientation="Horizontal" Spacing="7" VerticalAlignment="Center">
                                <Border Style="{StaticResource AppKeycapStyle}">
                                    <TextBlock Text="Ctrl+," FontFamily="{StaticResource AppMonoFontFamily}" FontWeight="SemiBold" Foreground="{ThemeResource TextFillColorPrimaryBrush}" />
                                </Border>
                                <TextBlock x:Name="HintSettingsText" Text="Settings" Foreground="{ThemeResource TextFillColorSecondaryBrush}" VerticalAlignment="Center" />
                            </StackPanel>

                            <StackPanel Orientation="Horizontal" Spacing="7" VerticalAlignment="Center">
                                <Border Style="{StaticResource AppKeycapStyle}">
                                    <TextBlock Text="Ctrl+Shift+?" FontFamily="{StaticResource AppMonoFontFamily}" FontWeight="SemiBold" Foreground="{ThemeResource TextFillColorPrimaryBrush}" />
                                </Border>
                                <TextBlock x:Name="HintShortcutsText" Text="Shortcuts" Foreground="{ThemeResource TextFillColorSecondaryBrush}" VerticalAlignment="Center" />
                            </StackPanel>

                            <StackPanel Orientation="Horizontal" Spacing="7" VerticalAlignment="Center">
                                <Border Style="{StaticResource AppKeycapStyle}">
                                    <TextBlock Text="Ctrl+Shift+H" FontFamily="{StaticResource AppMonoFontFamily}" FontWeight="SemiBold" Foreground="{ThemeResource TextFillColorPrimaryBrush}" />
                                </Border>
                                <TextBlock x:Name="HintHideText" Text="Hide Bar" Foreground="{ThemeResource TextFillColorSecondaryBrush}" VerticalAlignment="Center" />
                            </StackPanel>
                        </StackPanel>
                    </StackPanel>
                </ScrollViewer>

                <Button
                    x:Name="HideHintsBarButton"
                    Grid.Column="1"
                    Background="Transparent"
                    BorderThickness="0"
                    CornerRadius="6"
                    Padding="8,6"
                    VerticalAlignment="Center"
                    HorizontalAlignment="Right"
                    Click="HideHintsBarButton_Click"
                    ToolTipService.ToolTip="Hide Shortcut Hints Bar (Ctrl+Shift+H)"
                    AutomationProperties.AutomationId="HideHintsBarButton"
                    AutomationProperties.Name="Hide shortcut hints bar">
                    <FontIcon Glyph="&#xE8BB;" FontSize="11" Foreground="{ThemeResource TextFillColorSecondaryBrush}" />
                </Button>
            </Grid>
        </Border>
    </Grid>
</Window>
```

## 4. `MainWindow.xaml.cs` Essential Behaviors

### Initialization & Cleanup
- `ExtendsContentIntoTitleBar = true;`
- `SetTitleBar(TitleBarDragRegion);` (drag region covers only Column 0 so `CommandBar` buttons stay clickable).
- `AppWindow.Resize(new SizeInt32(1240, 800));`
- Load `Assets\AppIcon.ico` via `AppWindow.SetIcon(iconPath)` if present.
- Subscribe to `SettingsChanged` and `UISettings.ColorValuesChanged`, dispatching back via
  `DispatcherQueue.TryEnqueue(ApplyThemeAndLocalization)`. Unsubscribe all handlers in `Closed`.

### Title Bar Caption Color Sync (Light vs Dark)
```csharp
ElementTheme theme = _state.Settings.ResolveElementTheme();
WindowRootGrid.RequestedTheme = theme;
ShortcutHintsBar.RequestedTheme = theme;
ShortcutHintsBar.Visibility = _state.Settings.Current.ShowShortcutHintsBar
    ? Visibility.Visible : Visibility.Collapsed;

bool isDark = theme == ElementTheme.Dark ||
              (theme == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark);

if (AppWindowTitleBar.IsCustomizationSupported())
{
    var tb = AppWindow.TitleBar;
    tb.ButtonBackgroundColor = Colors.Transparent;
    tb.ButtonInactiveBackgroundColor = Colors.Transparent;
    tb.ButtonForegroundColor = isDark ? Colors.White : Colors.Black;
    tb.ButtonHoverForegroundColor = isDark ? Colors.White : Colors.Black;
    tb.ButtonHoverBackgroundColor = isDark
        ? Color.FromArgb(30, 255, 255, 255)
        : Color.FromArgb(20, 0, 0, 0);
    tb.ButtonPressedBackgroundColor = isDark
        ? Color.FromArgb(50, 255, 255, 255)
        : Color.FromArgb(35, 0, 0, 0);
}
```

### Theme Icon Mapping (Segoe Fluent Icons)
- Dark: `\uE708` (Moon)
- Light: `\uE706` (Sun)
- System: `\uE793` (Contrast / Theme)

### Global Keyboard Shortcuts (`WindowRootGrid_KeyDown`)
Use `InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control/Shift).HasFlag(CoreVirtualKeyStates.Down)`:
- `F5` → Trigger primary refresh action
- `Ctrl + 1..N` → Select corresponding `NavigationViewItem`
- `Ctrl + ,` (`(VirtualKey)188`) → Open `SettingsDialog`
- `Ctrl + Shift + ?` (`(VirtualKey)191`) → Open `ShortcutsDialog`
- `Ctrl + Shift + H` → Toggle `ShowShortcutHintsBar` and save settings

### Dialog Re-entrancy Guard
Maintain `private bool _isDialogOpen;` and guard every `ContentDialog.ShowAsync()` call with
`try { ... } finally { _isDialogOpen = false; }`, always setting `XamlRoot = Content.XamlRoot`
and `RequestedTheme = WindowRootGrid.RequestedTheme`.
