using System.Windows;
using System.Windows.Media;
using Focus.Appearance;
using Focus.Domain.Entities;
using AccountTheme = Focus.Domain.Entities.ThemeMode;

namespace Focus.Desktop.Services;

internal static class DesktopTheme
{
    internal static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    internal static void Apply(ResourceDictionary resources, AppearanceSettings value)
    {
        var palette = value.Palette();
        var dark = ThemeColors.IsDark(palette.Background);
        var custom = value.Mode == AccountTheme.Custom;
        var colors = new Dictionary<string, string>
        {
            ["Canvas"] = palette.Background,
            ["Surface"] = palette.Surface,
            ["Raised"] = custom ? palette.Surface : dark ? "#302842" : "#EEEBF6",
            ["Ink"] = palette.Text,
            ["Muted"] = custom ? palette.Text : dark ? "#BFB6D3" : "#615A75",
            ["Accent"] = palette.Accent,
            ["OnAccent"] = ThemeColors.OnAccent(palette.Accent),
            ["Border"] = custom ? palette.Accent : dark ? "#9B8AB0" : "#817990",
            ["Attention"] = custom ? palette.Text : dark ? "#FFB6CA" : "#932744"
        };
        foreach (var (name, hex) in colors)
            resources[name] = Brush(hex);
        resources[SystemColors.WindowBrushKey] = resources["Surface"];
        resources[SystemColors.WindowTextBrushKey] = resources["Ink"];
        resources[SystemColors.ControlBrushKey] = resources["Raised"];
        resources[SystemColors.ControlTextBrushKey] = resources["Ink"];
        resources[SystemColors.HighlightBrushKey] = resources["Accent"];
        resources[SystemColors.HighlightTextBrushKey] = resources["OnAccent"];
    }
}
