using System.IO;
using System.Windows;
using Focus.Agent.Sync;
using Focus.Desktop.Services;
using Focus.Domain.Entities;

namespace Focus.Desktop;

public partial class SettingsWindow : Window
{
    private sealed record Choice<T>(T Value, string Label);
    private readonly DesktopSettings _original;

    internal SettingsWindow(DesktopSettings current, bool signedIn, AvatarVisibility visibility, NotificationIntensity intensity)
    {
        InitializeComponent();
        _original = current;
        ApiAddress.Text = current.ApiOrigin;
        WebAddress.Text = current.DashboardOrigin;
        Minimize.IsChecked = current.MinimizeToTray;
        ShowPlayer.IsChecked = current.ShowAvatar;
        AvatarFolder.Text = current.AvatarFolder ?? "";
        VisionFolder.Text = current.VisionFolder ?? "";
        PythonPath.Text = current.PythonPath ?? "";
        Camera.Text = current.CameraIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ServerControls.IsEnabled = !signedIn;
        ServerHint.Visibility = signedIn ? Visibility.Visible : Visibility.Collapsed;
        AvatarOptions.Visibility = signedIn ? Visibility.Visible : Visibility.Collapsed;
        AvatarVisibilityBox.ItemsSource = new Choice<AvatarVisibility>[]
        {
            new(AvatarVisibility.AlwaysVisible, "Всегда виден"),
            new(AvatarVisibility.OnlyWhenNeeded, "По необходимости"),
            new(AvatarVisibility.NotificationsOnly, "Только уведомления"),
            new(AvatarVisibility.Hidden, "Скрыт")
        };
        IntensityBox.ItemsSource = new Choice<NotificationIntensity>[]
        {
            new(NotificationIntensity.Quiet, "Спокойно"),
            new(NotificationIntensity.Balanced, "Сбалансированно"),
            new(NotificationIntensity.Active, "Активно")
        };
        AvatarVisibilityBox.SelectedValue = visibility;
        IntensityBox.SelectedValue = intensity;
    }

    internal DesktopSettings? Result { get; private set; }
    internal AvatarVisibility AvatarVisibility => (AvatarVisibility)AvatarVisibilityBox.SelectedValue;
    internal NotificationIntensity Intensity => (NotificationIntensity)IntensityBox.SelectedValue;

    private void Cloud_Click(object sender, RoutedEventArgs e)
    {
        ApiAddress.Text = DesktopSettings.Cloud;
        WebAddress.Text = DesktopSettings.Cloud;
    }

    private void Local_Click(object sender, RoutedEventArgs e)
    {
        ApiAddress.Text = DesktopSettings.LocalApi;
        WebAddress.Text = DesktopSettings.LocalDashboard;
    }

    private void PickAvatar_Click(object sender, RoutedEventArgs e) => PickFolder(AvatarFolder);
    private void PickVision_Click(object sender, RoutedEventArgs e) => PickFolder(VisionFolder);

    private void PickFolder(System.Windows.Controls.TextBox field)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog();
        if (dialog.ShowDialog(this) == true)
            field.Text = dialog.FolderName;
    }

    private void PickPython_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Python (python.exe)|python.exe", CheckFileExists = true };
        if (dialog.ShowDialog(this) == true)
            PythonPath.Text = dialog.FileName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!int.TryParse(Camera.Text, out var index) || index is < 0 or > 15)
                throw new ArgumentException("Индекс камеры должен быть от 0 до 15.");

            Result = _original with
            {
                ApiOrigin = AgentApi.ParseOrigin(ApiAddress.Text.Trim()).GetLeftPart(UriPartial.Authority),
                DashboardOrigin = AgentApi.ParseOrigin(WebAddress.Text.Trim()).GetLeftPart(UriPartial.Authority),
                MinimizeToTray = Minimize.IsChecked == true,
                ShowAvatar = ShowPlayer.IsChecked == true,
                AvatarFolder = ReadPath(AvatarFolder.Text),
                VisionFolder = ReadPath(VisionFolder.Text),
                PythonPath = ReadPath(PythonPath.Text),
                CameraIndex = index
            };
            DialogResult = true;
        }
        catch (ArgumentException error)
        {
            Error.Text = error.ParamName is null ? error.Message : "Проверьте адрес, индекс камеры и пути к компонентам.";
        }
    }

    private static string? ReadPath(string text)
    {
        var path = text.Trim();
        if (path.Length == 0)
            return null;
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException("Укажите полный путь к компоненту.");
        return Path.GetFullPath(path);
    }
}
