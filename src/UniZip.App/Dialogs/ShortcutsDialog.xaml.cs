using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using UniZip.App.Services;
using UniZip.Core.Models;

namespace UniZip.App.Dialogs;

public sealed partial class ShortcutsDialog : ContentDialog
{
    public ShortcutsDialog(AppLanguage lang)
    {
        InitializeComponent();
        TitleText.Text = LocalizationService.Get("ShortcutsTitle", lang);
        CloseButtonText = LocalizationService.Get("CloseModal", lang);
        AutomationProperties.SetName(ModalCloseButton, LocalizationService.Get("CloseModal", lang));

        var entries = new (string Key, string DescKey)[]
        {
            ("Ctrl + N", "ScAdd"),
            ("Ctrl + E", "ScExtract"),
            ("Ctrl + T", "ScTest"),
            ("Ctrl + Shift + U", "ScEncryptExe"),
            ("Ctrl + Shift + K", "ScOpenPw"),
            ("Ctrl + Shift + C", "ScHash"),
            ("Ctrl + Shift + T", "ScNewTab"),
            ("Ctrl + Shift + W", "ScCloseTab"),
            ("Ctrl + Tab", "ScNextTab"),
            ("Ctrl + Shift + D", "ScDualPane"),
            ("Ctrl + + / - / 0", "ScZoom"),
            ("F2", "ScRename"),
            ("F7", "ScNewFolder"),
            ("Alt + Up / Backspace", "ScParent"),
            ("F5", "ScRefresh"),
            ("Ctrl + ,", "ScSettings"),
            ("Ctrl + Shift + H", "ScHints"),
            ("Ctrl + Shift + ?", "ScShortcuts")
        };

        var mono = ThemeService.BuildMonoFontFamily();
        foreach (var (shortcut, descKey) in entries)
        {
            var row = new Grid { Padding = new Thickness(4, 3, 4, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(172) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var pill = new Border
            {
                Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 3, 8, 3),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = shortcut,
                    FontFamily = mono,
                    FontSize = 11.5,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
                }
            };

            var desc = new TextBlock
            {
                Text = LocalizationService.Get(descKey, lang),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };

            Grid.SetColumn(pill, 0);
            Grid.SetColumn(desc, 1);
            row.Children.Add(pill);
            row.Children.Add(desc);
            ShortcutRowsPanel.Children.Add(row);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
