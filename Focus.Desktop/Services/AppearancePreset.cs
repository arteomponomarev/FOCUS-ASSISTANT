using Focus.Domain.Entities;

namespace Focus.Desktop.Services;

internal sealed record AppearancePreset(string Label, AppearanceSettings Settings)
{
    internal static IReadOnlyList<AppearancePreset> All { get; } =
    [
        new("Светлая", AppearanceSettings.Default),
        new("Тёмная", new(ThemeMode.Dark, null, 0)),
        new("Океан", new(ThemeMode.Custom, new("#0B1C2B", "#142B3E", "#EAF6FF", "#79C9F0"), 0)),
        new("Лес", new(ThemeMode.Custom, new("#13231C", "#1D3328", "#ECFAF1", "#9BDBAF"), 0)),
        new("Песок", new(ThemeMode.Custom, new("#F6EEDF", "#FFFAF1", "#352718", "#925121"), 0))
    ];

    internal bool Matches(AppearanceSettings current) =>
        Settings.Mode == current.Mode && Settings.Custom == current.Custom;
}
