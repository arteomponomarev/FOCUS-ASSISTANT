using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows;
using Focus.Agent.Sync;
using Focus.Desktop.Services;
using Focus.Domain.Entities;

namespace Focus.Desktop;

public partial class SettingsWindow : Window
{
    private sealed record Choice<T>(T Value, string Label)
    {
        public override string ToString() => Label;
    }
    private readonly DesktopSettings _original;

    internal SettingsWindow(DesktopSettings current, bool signedIn, AvatarVisibility visibility, NotificationIntensity intensity, string? avatarId = null)
    {
        InitializeComponent();
        ExtensionBrowser.ItemsSource = new[] { ExtensionTarget.Chrome, ExtensionTarget.Edge };
        ExtensionBrowser.SelectedIndex = 0;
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
        Characters.SelectedValue = avatarId is "fox" or "frog" ? avatarId : "orbit";
        AvatarVisibilityBox.SelectedValue = visibility;
        IntensityBox.SelectedValue = intensity;
    }

    internal DesktopSettings? Result { get; private set; }
    internal AvatarVisibility AvatarVisibility => (AvatarVisibility)AvatarVisibilityBox.SelectedValue;
    internal string? AvatarId => Characters.SelectedValue is "orbit" ? null : Characters.SelectedValue as string;
    internal NotificationIntensity Intensity => (NotificationIntensity)IntensityBox.SelectedValue;

    private Focus.Desktop.ViewModels.DesktopViewModel Model => (Focus.Desktop.ViewModels.DesktopViewModel)DataContext;
    private async void Appearance_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AppearanceWindow(Model.Appearance) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.Result is { } selected && selected != Model.Appearance)
            await Model.UpdateAppearanceAsync(selected);
    }

    private async void SessionTracking_Click(object sender, RoutedEventArgs e)
    {
        if (Model.CanChangeTracking)
            await Model.SetTrackingAsync(SessionActivity.IsChecked == true, SessionCamera.IsChecked == true);
    }

    private async void AllowActivity_Click(object sender, RoutedEventArgs e) => await ConsentAsync(false);
    private async void AllowCamera_Click(object sender, RoutedEventArgs e) => await ConsentAsync(true);

    private async Task ConsentAsync(bool camera)
    {
        var text = camera ? "Разрешить камеру? Кадры остаются на ПК. На сервер передаются сводные показатели присутствия и времени взгляда на экран."
            : "Разрешить сбор имён процессов, количества нажатий, кликов, переключений и времени простоя?";
        if (System.Windows.MessageBox.Show(this, text, "Focus Assistant", MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            await Model.ConsentAsync(camera, true);
    }

    private async void DenyActivity_Click(object sender, RoutedEventArgs e) => await Model.ConsentAsync(false, false);
    private async void DenyCamera_Click(object sender, RoutedEventArgs e) => await Model.ConsentAsync(true, false);
    private void ExtensionBrowser_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        ExtensionHint.Text = "";
        ExtensionPath.Visibility = Visibility.Collapsed;
    }

    private void ConnectExtension_Click(object sender, RoutedEventArgs e)
    {
        if (ExtensionBrowser.SelectedItem is not ExtensionTarget browser)
            return;
        var folder = BrowserExtension.FindFolder(AppContext.BaseDirectory);
        if (folder is null)
        {
            ExtensionHint.Text = "Не найдены файлы расширения. Переустановите Focus Assistant или распакуйте весь ZIP.";
            ExtensionPath.Visibility = Visibility.Collapsed;
            return;
        }

        ExtensionPath.Text = folder;
        ExtensionPath.Visibility = Visibility.Visible;
        try
        {
            var launch = BrowserExtension.GetLaunchInfo(browser);
            if (launch is null)
            {
                ExtensionHint.Text = $"Не найден {browser.Name}. Выберите другой браузер или откройте {browser.Page} вручную.";
                return;
            }
            Process.Start(launch)?.Dispose();
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or IOException
                                      or UnauthorizedAccessException or SecurityException)
        {
            ExtensionHint.Text = $"Не удалось открыть браузер. Откройте {browser.Page} вручную и выберите папку ниже.";
            return;
        }

        string copyHint;
        try
        {
            Clipboard.SetText(folder);
            copyHint = "Путь скопирован.";
        }
        catch (ExternalException)
        {
            copyHint = "Скопируйте путь из поля ниже.";
        }
        ExtensionHint.Text = $"{copyHint} Включите режим разработчика и нажмите «Загрузить распакованное расширение». " +
                             "Вставьте путь в адресную строку окна выбора папки и подтвердите выбор.";
        ExtensionPath.BringIntoView();
    }

    private async void Websites_Click(object sender, RoutedEventArgs e)
    {
        await Model.SetWebsiteTrackingAsync(Websites.IsChecked == true);
        Websites.IsChecked = Model.WebsiteTracking;
        RuleMessage.Text = Model.Message;
    }

    private async void Applications_Click(object sender, RoutedEventArgs e)
    {
        var profiles = Model.Profiles.Where(p => p.Id.HasValue).ToArray();
        if (profiles.Length == 0)
        {
            RuleMessage.Text = "Сначала создайте рабочий профиль на сайте.";
            return;
        }

        var dialog = new ApplicationRuleWindow(profiles, Model.Session?.WorkProfileId ?? Model.PickedProfile) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.Selection is { } selected)
        {
            await Model.SetApplicationRuleAsync(selected.Profile, selected.Rule);
            RuleMessage.Text = Model.Message.Length > 0 ? Model.Message : "Правило сохранено. Обновление займёт до 15 секунд.";
        }
    }

    private async void Gaze_Click(object sender, RoutedEventArgs e) => await Model.ToggleGazeAsync();
    private async void Retry_Click(object sender, RoutedEventArgs e) => await Model.RetryAsync();
    private async void Logout_Click(object sender, RoutedEventArgs e)
    {
        await Model.SignOutAsync();
        DialogResult = false;
    }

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
