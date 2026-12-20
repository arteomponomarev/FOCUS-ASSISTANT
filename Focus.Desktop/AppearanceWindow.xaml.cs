using System.Windows;
using Focus.Appearance;
using Focus.Desktop.Services;
using Focus.Domain.Entities;

namespace Focus.Desktop;

public partial class AppearanceWindow : Window
{
    private readonly AppearanceSettings _initial;

    internal AppearanceWindow(AppearanceSettings appearance)
    {
        _initial = appearance;
        InitializeComponent();
        Mode.ItemsSource = AppearancePreset.All;
        Mode.SelectedItem = AppearancePreset.All.FirstOrDefault(preset => preset.Matches(appearance));
        UpdatePreview(this, new RoutedEventArgs());
    }

    internal AppearanceSettings? Result { get; private set; }

    private void UpdatePreview(object sender, RoutedEventArgs e)
    {
        var preset = Mode.SelectedItem as AppearancePreset;
        var palette = (preset?.Settings ?? _initial).Palette();
        Save.IsEnabled = preset is not null && !preset.Matches(_initial);
        PreviewCanvas.Background = DesktopTheme.Brush(palette.Background);
        PreviewSurface.Background = DesktopTheme.Brush(palette.Surface);
        PreviewText.Foreground = DesktopTheme.Brush(palette.Text);
        PreviewAccent.Background = DesktopTheme.Brush(palette.Accent);
        PreviewAction.Foreground = DesktopTheme.Brush(ThemeColors.OnAccent(palette.Accent));
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (Mode.SelectedItem is AppearancePreset preset)
        {
            Result = preset.Settings with { Revision = _initial.Revision };
            DialogResult = true;
        }
    }
}
