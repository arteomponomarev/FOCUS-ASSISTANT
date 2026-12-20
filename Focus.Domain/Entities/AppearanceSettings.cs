using Focus.Appearance;

namespace Focus.Domain.Entities;

public enum ThemeMode { Light, Dark, Custom }

public sealed record CustomTheme(string Background, string Surface, string Text, string Accent);

public sealed record AppearanceSettings(ThemeMode Mode, CustomTheme? Custom, int Revision)
{
    public static readonly AppearanceSettings Default = new(ThemeMode.Light, null, 0);

    public CustomTheme Palette() => Mode switch
    {
        ThemeMode.Custom when Custom is not null => Custom,
        ThemeMode.Dark => new(ThemeColors.DarkBackground, ThemeColors.DarkSurface, ThemeColors.DarkText, ThemeColors.DarkAccent),
        _ => new(ThemeColors.LightBackground, ThemeColors.LightSurface, ThemeColors.LightText, ThemeColors.LightAccent)
    };
}
