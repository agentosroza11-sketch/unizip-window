using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using UniZip.App.Services;
using UniZip.Core.Models;

namespace UniZip.App.Dialogs;

public sealed partial class ShortcutsDialog : ContentDialog
{
    private sealed record ShortcutEntry(string CategoryKey, string KeyDisplay, string DescKey);

    private static readonly ShortcutEntry[] AllEntries =
    [
        // Archives & Files
        new("ShortcutsCatArchive", "Ctrl+N", "ScAdd"),
        new("ShortcutsCatArchive", "Ctrl+E", "ScExtract"),
        new("ShortcutsCatArchive", "Ctrl+T", "ScTest"),
        new("ShortcutsCatArchive", "F2", "ScRename"),
        new("ShortcutsCatArchive", "F7", "ScNewFolder"),
        new("ShortcutsCatArchive", "Alt+Up / Backspace", "ScParent"),
        new("ShortcutsCatArchive", "F5", "ScRefresh"),

        // Security & Tools
        new("ShortcutsCatSecurity", "Ctrl+Shift+U", "ScEncryptExe"),
        new("ShortcutsCatSecurity", "Ctrl+Shift+K", "ScOpenPw"),
        new("ShortcutsCatSecurity", "Ctrl+Shift+C", "ScHash"),

        // Tabs, View & App
        new("ShortcutsCatWorkspace", "Ctrl+Shift+T", "ScNewTab"),
        new("ShortcutsCatWorkspace", "Ctrl+Shift+W", "ScCloseTab"),
        new("ShortcutsCatWorkspace", "Ctrl+Tab", "ScNextTab"),
        new("ShortcutsCatWorkspace", "Ctrl+Shift+D", "ScDualPane"),
        new("ShortcutsCatWorkspace", "Ctrl + / - / 0", "ScZoom"),
        new("ShortcutsCatWorkspace", "Ctrl+,", "ScSettings"),
        new("ShortcutsCatWorkspace", "Ctrl+Shift+H", "ScHints"),
        new("ShortcutsCatWorkspace", "Ctrl+Shift+?", "ScShortcuts")
    ];

    private readonly AppLanguage _lang;
    private readonly FontFamily _monoFont;

    public ShortcutsDialog(AppLanguage lang, double hostWidth = 0, double hostHeight = 0)
    {
        InitializeComponent();
        _lang = lang;
        _monoFont = ThemeService.BuildMonoFontFamily();

        if (hostWidth > 0)
            DialogRootGrid.MinWidth = Math.Clamp(hostWidth - 96, 360, 440);
        if (hostHeight > 0)
            DialogRootGrid.MaxHeight = Math.Clamp(hostHeight - 160, 340, 520);

        DialogTitleText.Text = LocalizationService.Get("ShortcutsTitle", lang);
        SearchBox.PlaceholderText = LocalizationService.Get("ShortcutsFilterPlaceholder", lang);
        FooterTipText.Text = LocalizationService.Get("ShortcutsFooterTip", lang);
        CloseButtonText = LocalizationService.Get("CloseModal", lang);
        EmptyStateText.Text = LocalizationService.Get("ShortcutsNoMatch", lang);
        AutomationProperties.SetName(ShortcutsModalCloseButton, LocalizationService.Get("CloseModal", lang));
        AutomationProperties.SetName(SearchBox, LocalizationService.Get("ShortcutsFilterPlaceholder", lang));

        RenderGroups(string.Empty);
    }

    private void RenderGroups(string filter)
    {
        ShortcutGroupsPanel.Children.Clear();
        string q = filter.Trim();

        var captionStyle = Application.Current.Resources["AppCaptionStyle"] as Style;
        var rowCardStyle = Application.Current.Resources["AppSettingsRowStyle"] as Style;
        var keycapStyle = Application.Current.Resources["AppKeycapStyle"] as Style;

        string[] categoryOrder = ["ShortcutsCatArchive", "ShortcutsCatSecurity", "ShortcutsCatWorkspace"];
        int totalMatched = 0;

        foreach (string catKey in categoryOrder)
        {
            var matched = AllEntries
                .Where(e => e.CategoryKey == catKey)
                .Where(e =>
                {
                    if (string.IsNullOrEmpty(q)) return true;
                    string desc = LocalizationService.Get(e.DescKey, _lang);
                    return desc.Contains(q, StringComparison.OrdinalIgnoreCase)
                           || e.KeyDisplay.Contains(q, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();

            if (matched.Count == 0) continue;
            totalMatched += matched.Count;

            var groupPanel = new StackPanel { Spacing = 6 };

            var headerText = new TextBlock
            {
                Text = LocalizationService.Get(catKey, _lang),
                Style = captionStyle,
                FontWeight = FontWeights.SemiBold
            };
            groupPanel.Children.Add(headerText);

            var grid = new Grid
            {
                ColumnSpacing = 12,
                RowSpacing = 8
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            for (int i = 0; i < matched.Count; i++)
            {
                var entry = matched[i];
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                var descBlock = new TextBlock
                {
                    Text = LocalizationService.Get(entry.DescKey, _lang),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };

                var keycapBorder = new Border
                {
                    Style = keycapStyle,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Child = new TextBlock
                    {
                        Text = entry.KeyDisplay,
                        FontFamily = _monoFont,
                        FontWeight = FontWeights.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };

                Grid.SetRow(descBlock, i);
                Grid.SetColumn(descBlock, 0);
                Grid.SetRow(keycapBorder, i);
                Grid.SetColumn(keycapBorder, 1);

                grid.Children.Add(descBlock);
                grid.Children.Add(keycapBorder);
            }

            groupPanel.Children.Add(new Border
            {
                Style = rowCardStyle,
                Padding = new Thickness(12, 10, 12, 10),
                Child = grid
            });

            ShortcutGroupsPanel.Children.Add(groupPanel);
        }

        EmptyStateText.Visibility = totalMatched == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        RenderGroups(sender.Text ?? string.Empty);
    }

    private void ModalCloseButton_Click(object sender, RoutedEventArgs e) => Hide();
}
