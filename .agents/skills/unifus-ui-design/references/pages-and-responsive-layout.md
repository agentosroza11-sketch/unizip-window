# Pages & Responsive Layout Patterns

Every page in the Unifus design system follows a consistent top-to-bottom rhythm, responsive
`840px` breakpoint, flat surface composition, and safe WinUI 3 event/picker lifecycle.

## 1. Standard Page Skeleton

```xml
<Page
    x:Class="MyApp.Pages.SamplePage"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

    <Grid>
        <VisualStateManager.VisualStateGroups>
            <VisualStateGroup>
                <VisualState x:Name="WideState">
                    <VisualState.StateTriggers>
                        <AdaptiveTrigger MinWindowWidth="840" />
                    </VisualState.StateTriggers>
                    <VisualState.Setters>
                        <Setter Target="PageScrollViewer.Padding" Value="24,16,24,24" />
                        <!-- Restore multi-column positions if page uses adaptive grids -->
                    </VisualState.Setters>
                </VisualState>
                <VisualState x:Name="CompactState">
                    <VisualState.StateTriggers>
                        <AdaptiveTrigger MinWindowWidth="0" />
                    </VisualState.StateTriggers>
                    <VisualState.Setters>
                        <Setter Target="PageScrollViewer.Padding" Value="12,12,12,16" />
                        <!-- Stack multi-column cells vertically via Grid.Row / Grid.Column / Grid.ColumnSpan -->
                    </VisualState.Setters>
                </VisualState>
            </VisualStateGroup>
        </VisualStateManager.VisualStateGroups>

        <ScrollViewer x:Name="PageScrollViewer" Padding="24,16,24,24" VerticalScrollBarVisibility="Auto">
            <StackPanel Spacing="16" MaxWidth="980" HorizontalAlignment="Stretch">
                <!-- 1. Page Header -->
                <StackPanel Spacing="4">
                    <TextBlock
                        x:Name="HeaderTitleText"
                        Text="Page Title"
                        Style="{StaticResource AppPageTitleStyle}"
                        AutomationProperties.AutomationId="SampleHeaderTitle" />
                    <TextBlock
                        x:Name="HeaderSubText"
                        Text="Concise description of what this page controls."
                        Style="{StaticResource AppSubtitleStyle}" />
                </StackPanel>

                <!-- 2. Closable Feedback InfoBar -->
                <InfoBar x:Name="StatusInfoBar" IsOpen="False" IsClosable="True" />

                <!-- 3. Form Section Surface -->
                <Border Style="{StaticResource AppSurfaceStyle}">
                    <StackPanel Spacing="12">
                        <Grid ColumnDefinitions="*,Auto" ColumnSpacing="10">
                            <TextBlock Text="Section Heading" Style="{StaticResource AppSectionTitleStyle}" VerticalAlignment="Center" />
                            <Button Grid.Column="1" Content="Secondary Action" />
                        </Grid>
                        <!-- Controls -->
                    </StackPanel>
                </Border>

                <!-- 4. Standalone Expander (NEVER inside an outer card Border) -->
                <Expander
                    Header="Advanced Options"
                    HorizontalAlignment="Stretch"
                    HorizontalContentAlignment="Stretch"
                    IsExpanded="True">
                    <!-- Adaptive 2-column options grid -->
                </Expander>

                <!-- 5. Progress & Primary Action Footer Card -->
                <Border Style="{StaticResource AppSurfaceStyle}">
                    <StackPanel Spacing="10">
                        <Grid ColumnDefinitions="*,Auto">
                            <TextBlock x:Name="ProgressStatusText" Text="READY" FontWeight="SemiBold" VerticalAlignment="Center" AutomationProperties.LiveSetting="Polite" />
                            <TextBlock x:Name="ProgressMetaText" Grid.Column="1" Style="{StaticResource AppCaptionStyle}" VerticalAlignment="Center" AutomationProperties.LiveSetting="Polite" />
                        </Grid>
                        <ProgressBar x:Name="MainProgressBar" Minimum="0" Maximum="100" Value="0" Height="6" CornerRadius="3" AutomationProperties.Name="Operation progress" />
                        <Grid ColumnDefinitions="*,Auto,Auto" ColumnSpacing="10">
                            <TextBlock Text="Short safety or status hint" Style="{StaticResource AppCaptionStyle}" VerticalAlignment="Center" TextWrapping="Wrap" />
                            <Button x:Name="CancelButton" Grid.Column="1" Content="Cancel" IsEnabled="False" />
                            <Button x:Name="PrimaryActionButton" Grid.Column="2" Style="{StaticResource AccentButtonStyle}" Padding="20,6">
                                <StackPanel Orientation="Horizontal" Spacing="6">
                                    <FontIcon Glyph="&#xE768;" FontSize="12" />
                                    <TextBlock Text="START" FontWeight="SemiBold" />
                                </StackPanel>
                            </Button>
                        </Grid>
                    </StackPanel>
                </Border>
            </StackPanel>
        </ScrollViewer>
    </Grid>
</Page>
```

## 2. Adaptive 3-Column & 2-Column Form Grid Pattern

Pre-declare `Auto` rows so `VisualState.Setters` can reflow columns cleanly without code-behind:

```xml
<Grid ColumnDefinitions="*,*,*" ColumnSpacing="12" RowSpacing="10">
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
        <RowDefinition Height="Auto" />
    </Grid.RowDefinitions>

    <StackPanel x:Name="Row1Col0" Grid.Row="0" Grid.Column="0" Spacing="4">
        <TextBlock Text="Field 1" Style="{StaticResource AppFieldLabelStyle}" />
        <ComboBox HorizontalAlignment="Stretch" />
    </StackPanel>
    <StackPanel x:Name="Row1Col1" Grid.Row="0" Grid.Column="1" Spacing="4">
        <TextBlock Text="Field 2" Style="{StaticResource AppFieldLabelStyle}" />
        <ComboBox HorizontalAlignment="Stretch" />
    </StackPanel>
    <StackPanel x:Name="Row1Col2" Grid.Row="0" Grid.Column="2" Spacing="4">
        <TextBlock Text="Field 3" Style="{StaticResource AppFieldLabelStyle}" />
        <ComboBox HorizontalAlignment="Stretch" />
    </StackPanel>
</Grid>
```

In `CompactState` (`MinWindowWidth="0"`):
- Set `Row1Col0.(Grid.ColumnSpan) = 3`
- Set `Row1Col1.(Grid.Row) = 1`, `Grid.Column = 0`, `Grid.ColumnSpan = 3`
- Set `Row1Col2.(Grid.Row) = 2`, `Grid.Column = 0`, `Grid.ColumnSpan = 3`

In `WideState` (`MinWindowWidth="840"`), explicitly reset `Row1Col1` (`Row=0, Col=1`) and
`Row1Col2` (`Row=0, Col=2`) back to side-by-side layout.

## 3. Inline Summary Strip (Inside a Surface Card)

When revealing contextual metadata inside an existing `AppSurfaceStyle` card (e.g., inspected
file details), use a borderless subtle strip:

```xml
<Grid
    x:Name="SummaryStrip"
    Visibility="Collapsed"
    ColumnDefinitions="*,Auto"
    ColumnSpacing="12"
    Padding="10,8"
    Background="{ThemeResource SubtleFillColorSecondaryBrush}"
    CornerRadius="6">
    <StackPanel Spacing="2">
        <TextBlock x:Name="SummaryTitle" FontWeight="SemiBold" />
        <TextBlock x:Name="SummaryDetail" Style="{StaticResource AppCaptionStyle}" TextWrapping="Wrap" />
        <TextBlock x:Name="SummaryMono" Style="{StaticResource AppMonoStyle}" Foreground="{ThemeResource AccentTextFillColorPrimaryBrush}" IsTextSelectionEnabled="True" TextWrapping="Wrap" />
    </StackPanel>
    <Button Grid.Column="1" VerticalAlignment="Center" Content="Configure" />
</Grid>
```

## 4. Catalog / List Section Pattern (No Outer Card)

For lists of items (downloads, plugins, tools), place rows directly under a section heading:

```xml
<StackPanel Spacing="8">
    <Grid ColumnDefinitions="*,Auto">
        <StackPanel Spacing="2">
            <TextBlock Text="Items Directory" Style="{StaticResource AppSectionTitleStyle}" />
            <TextBlock x:Name="SubtitlePathText" Style="{StaticResource AppCaptionStyle}" />
        </StackPanel>
        <Button Grid.Column="1" Content="Open Folder" />
    </Grid>
    <StackPanel x:Name="ItemsContainer" Spacing="6" />
</StackPanel>
```

Each item row is a `Border` with `CardBackgroundFillColorDefaultBrush`, `CardStrokeColorDefaultBrush`,
`BorderThickness="1"`, `CornerRadius="8"`, `Padding="12,10"`, and a 2-column `Grid` (`*,Auto`,
`ColumnSpacing="12"`) with title+caption on the left and horizontal action buttons (`CornerRadius="6"`,
`Spacing="6"`) on the right.

## 5. Activity Log & Monospace Inspector Card

- Header row: `Grid ColumnDefinitions="*,Auto"` with section title on the left and a compact
  `CommandBar` (`Background="Transparent"`, `DefaultLabelPosition="Right"`,
  `OverflowButtonVisibility="Collapsed"`) for Export (`&#xE74E;`) and Clear (`&#xE74D;`).
- Log list: `ListView` (`MinHeight="200"`, `MaxHeight="340"`, `SelectionMode="None"`) with a
  `DataTemplate` rendering `TextBlock Style="{StaticResource AppMonoStyle}" TextWrapping="Wrap" Padding="2,2"`.

## 6. Code-Behind Lifecycle & Picker Rules

1. **Always subscribe in `Loaded` and unsubscribe in `Unloaded`**:
   ```csharp
   Loaded += (_, _) =>
   {
       _state.Settings.SettingsChanged += OnSettingsChanged;
       ApplyLocalization();
   };
   Unloaded += (_, _) => _state.Settings.SettingsChanged -= OnSettingsChanged;

   private void OnSettingsChanged(object? sender, EventArgs e)
       => DispatcherQueue.TryEnqueue(ApplyLocalization);
   ```
2. **Unpackaged WinUI 3 File/Folder Pickers**:
   Always initialize `FileOpenPicker`, `FileSavePicker`, and `FolderPicker` with the window HWND:
   ```csharp
   if (App.MainWindowInstance is not null)
       WinRT.Interop.InitializeWithWindow.Initialize(
           picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindowInstance));
   ```
3. **Standard `ShowInfo` Helper**:
   ```csharp
   private void ShowInfo(InfoBarSeverity severity, string title, string message)
   {
       StatusInfoBar.Severity = severity;
       StatusInfoBar.Title = title;
       StatusInfoBar.Message = message;
       StatusInfoBar.IsOpen = true;
   }
   ```
4. **Long-running Work**: Disable trigger controls (`SetBusy(true)`), pass `IProgress<T>` and
   `CancellationToken`, handle `OperationCanceledException` separately from errors, and reset
   state in `finally`.
