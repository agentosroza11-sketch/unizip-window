namespace UniZip.Core.Models;

public static class ColorPalettes
{
    public const string DefaultPaletteName = "Agentech Slate";

    public static IReadOnlyList<ColorPaletteDefinition> All { get; } =
    [
        new ColorPaletteDefinition(
            "Agentech Slate",
            "#4A607A",
            "#1E2631",
            ["#1E2631", "#E06C75", "#98C379", "#E5C07B", "#61AFEF", "#C678DD", "#56B6C2", "#ABB2BF"]),
        new ColorPaletteDefinition(
            "Ocean Blue",
            "#0078D4",
            "#0D2137",
            ["#0D2137", "#F14C4C", "#23D18B", "#F5F543", "#3B8EEA", "#D670D6", "#29B8DB", "#E5E5E5"]),
        new ColorPaletteDefinition(
            "Emerald Forest",
            "#10893E",
            "#0F261A",
            ["#0F261A", "#E5534B", "#3FB950", "#D29922", "#539BF5", "#B083F0", "#39C5CF", "#CDD9E5"]),
        new ColorPaletteDefinition(
            "Royal Indigo",
            "#5B5FC7",
            "#1A1B33",
            ["#1A1B33", "#FF6B8B", "#4ADE80", "#FACC15", "#60A5FA", "#A78BFA", "#22D3EE", "#E2E8F0"]),
        new ColorPaletteDefinition(
            "Amber Gold",
            "#C87D0B",
            "#2B2112",
            ["#2B2112", "#F87171", "#84CC16", "#FBBF24", "#38BDF8", "#E879F9", "#2DD4BF", "#FDE68A"]),
        new ColorPaletteDefinition(
            "Crimson Rose",
            "#C42B5E",
            "#2B131D",
            ["#2B131D", "#FB7185", "#4ADE80", "#FCD34D", "#60A5FA", "#F472B6", "#67E8F9", "#FFE4E6"]),
        new ColorPaletteDefinition(
            "Teal Mint",
            "#008575",
            "#0E2624",
            ["#0E2624", "#F87171", "#34D399", "#FBBF24", "#38BDF8", "#C084FC", "#2DD4BF", "#CCFBF1"]),
        new ColorPaletteDefinition(
            "Catppuccin Mocha",
            "#89B4FA",
            "#1E1E2E",
            ["#45475A", "#F38BA8", "#A6E3A1", "#F9E2AF", "#89B4FA", "#F5C2E7", "#94E2D5", "#BAC2DE"]),
        new ColorPaletteDefinition(
            "Nord Frost",
            "#5E81AC",
            "#2E3440",
            ["#3B4252", "#BF616A", "#A3BE8C", "#EBCB8B", "#81A1C1", "#B48EAD", "#88C0D0", "#E5E9F0"]),
        new ColorPaletteDefinition(
            "Dracula Purple",
            "#9B6DF0",
            "#282A36",
            ["#44475A", "#FF5555", "#50FA7B", "#F1FA8C", "#BD93F9", "#FF79C6", "#8BE9FD", "#F8F8F2"]),
        new ColorPaletteDefinition(
            "Tokyo Night",
            "#7AA2F7",
            "#1A1B26",
            ["#414868", "#F7768E", "#9ECE6A", "#E0AF68", "#7AA2F7", "#BB9AF7", "#7DCFFF", "#C0CAF5"]),
        new ColorPaletteDefinition(
            "Solarized Cyan",
            "#2AA198",
            "#002B36",
            ["#073642", "#DC322F", "#859900", "#B58900", "#268BD2", "#D33682", "#2AA198", "#EEE8D5"]),
        new ColorPaletteDefinition(
            "Gruvbox Warm",
            "#D65D0E",
            "#282828",
            ["#3C3836", "#CC241D", "#98971A", "#D79921", "#458588", "#B16286", "#689D6A", "#EBDBB2"]),
        new ColorPaletteDefinition(
            "Monochrome Graphite",
            "#6B7280",
            "#18181B",
            ["#27272A", "#D4D4D8", "#A1A1AA", "#E4E4E7", "#71717A", "#C4C4CC", "#9CA3AF", "#F4F4F5"])
    ];

    public static ColorPaletteDefinition Resolve(string? name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            foreach (var palette in All)
            {
                if (palette.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase))
                    return palette;
            }
        }
        return All[0];
    }
}
