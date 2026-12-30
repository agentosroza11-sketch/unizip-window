using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using UniZip.App.Services;
using UniZip.Core.Models;
using Windows.System;

namespace UniZip.App.Dialogs;

public sealed partial class ShortcutsDialog : ContentDialog
{
    private sealed record ShortcutEntry(string CategoryKey, string[] Keys, string DescKey);

    private static readonly ShortcutEntry[] AllEntries =
    [
        // Archives & Files
        new("ShortcutsCatArchive", ["Ctrl", "N"], "ScAdd"),
        new("ShortcutsCatArchive", ["Ctrl", "E"], "ScExtract"),
        new("ShortcutsCatArchive", ["Ctrl", "T"], "ScTest"),
        new("ShortcutsCatArchive", ["F2"], "ScRename"),
        new("ShortcutsCatArchive", ["F7"], "ScNewFolder"),
        new("ShortcutsCatArchive", ["Alt", "Up", "/", "Backspace"], "ScParent"),
        new("ShortcutsCatArchive", ["F5"], "ScRefresh"),

        // Security & Tools
        new("ShortcutsCatSecurity", ["Ctrl", "Shift", "U"], "ScEncryptExe"),
        new("ShortcutsCatSecurity", ["Ctrl", "Shift", "K"], "ScOpenPw"),
        new("ShortcutsCatSecurity", ["Ctrl", "Shift", "C"], "ScHash"),

        // Tabs, View & App
        new("ShortcutsCatWorkspace", ["Ctrl", "Shift", "T"], "ScNewTab"),
        new("ShortcutsCatWorkspace", ["Ctrl", "Shift", "W"], "ScCloseTab"),
        new("ShortcutsCatWorkspace", ["Ctrl", "Tab"], "ScNextTab"),
        new("ShortcutsCatWorkspace", ["Ctrl", "Shift", "D"], "ScDualPane"),
        new("ShortcutsCatWorkspace", ["Ctrl", "+", "/", "-", "/", "0"], "ScZoom"),
        new("ShortcutsCatWorkspace", ["Ctrl", ","], "ScSettings"),
        new("ShortcutsCatWorkspace", ["Ctrl", "Shift", "H"], "ScHints"),
        new("ShortcutsCatWorkspace", ["Ctrl", "Shift", "?"], "ScShortcuts")
    ];

    private readonly AppLanguage _lang;
    private readonly FontFamily _monoFont;

    public ShortcutsDialog(AppLanguage lang, double hostWidth = 0, double hostHeight = 0)
    {
        InitializeComponent();
        _lang = lang;
        _monoFont = ThemeService.BuildMonoFontFamily();

        if (hostWidth > 0)
            DialogRootGrid.Width = Math.Clamp(hostWidth - 64, 420, 640);
        if (hostHeight > 0)
            DialogRootGrid.MaxHeight = Math.Clamp(hostHeight - 64, 380, 620);

        TitleText.Text = LocalizationService.Get("ShortcutsTitle", lang);
        SubtitleText.Text = LocalizationService.Get("ShortcutsSubtitle", lang);
        SearchBox.PlaceholderText = LocalizationService.Get("ShortcutsFilterPlaceholder", lang);
        FooterTipText.Text = LocalizationService.Get("ShortcutsFooterTip", lang);
        FooterCloseButton.Content = LocalizationService.Get("CloseModal", lang);
        EmptyStateText.Text = LocalizationService.Get("ShortcutsNoMatch", lang);
        AutomationProperties.SetName(ModalCloseButton, LocalizationService.Get("CloseModal", lang));
        AutomationProperties.SetName(SearchBox, LocalizationService.Get("ShortcutsFilterPlaceholder", lang));

        RenderGroups(string.Empty);
    }

    private void RenderGroups(string filter)
    {
        ShortcutGroupsPanel.Children.Clear();
        string q = filter.Trim();

        var catHeaderStyle = (Style)DialogRootGrid.Resources["ShortcutCategoryHeaderStyle"];
        var cardBorderStyle = (Style)DialogRootGrid.Resources["ShortcutCardBorderStyle"];
        var dividerStyle = (Style)DialogRootGrid.Resources["ShortcutDividerStyle"];
        var keycapBorderStyle = (Style)DialogRootGrid.Resources["ShortcutKeycapBorderStyle"];
        var keycapTextStyle = (Style)DialogRootGrid.Resources["ShortcutKeycapTextStyle"];
        var sepTextStyle = (Style)DialogRootGrid.Resources["ShortcutSeparatorTextStyle"];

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
                    string keysJoined = string.Join(" ", e.Keys);
                    return desc.Contains(q, StringComparison.OrdinalIgnoreCase)
                           || keysJoined.Contains(q, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();

            if (matched.Count == 0) continue;
            totalMatched += matched.Count;

            var groupPanel = new StackPanel { Spacing = 6 };
            groupPanel.Children.Add(new TextBlock
            {
                Text = LocalizationService.Get(catKey, _lang),
                Style = catHeaderStyle
            });

            var rowsStack = new StackPanel();
            for (int i = 0; i < matched.Count; i++)
            {
                var entry = matched[i];
                if (i > 0)
                {
                    rowsStack.Children.Add(new Border { Style = dividerStyle });
                }

                var rowGrid = new Grid
                {
                    Padding = new Thickness(14, 9, 14, 9),
                    ColumnSpacing = 12
                };
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var descBlock = new TextBlock
                {
                    Text = LocalizationService.Get(entry.DescKey, _lang),
                    FontSize = 13,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };

                var keysPanel = BuildKeycapCluster(entry.Keys, keycapBorderStyle, keycapTextStyle, sepTextStyle);
                keysPanel.HorizontalAlignment = HorizontalAlignment.Right;
                keysPanel.VerticalAlignment = VerticalAlignment.Center;

                Grid.SetColumn(descBlock, 0);
                Grid.SetColumn(keysPanel, 1);
                rowGrid.Children.Add(descBlock);
                rowGrid.Children.Add(keysPanel);
                rowsStack.Children.Add(rowGrid);
            }

            groupPanel.Children.Add(new Border
            {
                Style = cardBorderStyle,
                Child = rowsStack
            });

            ShortcutGroupsPanel.Children.Add(groupPanel);
        }

        EmptyStateText.Visibility = totalMatched == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private StackPanel BuildKeycapCluster(
        string[] tokens,
        Style keycapBorderStyle,
        Style keycapTextStyle,
        Style sepTextStyle)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center
        };

        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            if (token == "/")
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "/",
                    Style = sepTextStyle,
                    Margin = new Thickness(2, 0, 2, 0)
                });
                continue;
            }

            if (i > 0 && tokens[i - 1] != "/")
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "+",
                    Style = sepTextStyle
                });
            }

            panel.Children.Add(new Border
            {
                Style = keycapBorderStyle,
                Child = new TextBlock
                {
                    Text = token,
                    FontFamily = _monoFont,
                    Style = keycapTextStyle
                }
            });
        }

        return panel;
    }

    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        RenderGroups(sender.Text ?? string.Empty);
    }

    private void OnDialogKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Hide();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
