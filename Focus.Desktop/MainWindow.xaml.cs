using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Focus.Desktop.Services;
using Focus.Desktop.ViewModels;
using Focus.Domain.Entities;
using Focus.Domain.Enums;
using Forms = System.Windows.Forms;

namespace Focus.Desktop;

public partial class MainWindow : Window
{
    private readonly DesktopViewModel _model;
    private readonly Forms.NotifyIcon _tray;
    private readonly Forms.ToolStripMenuItem _pause;
    private readonly Forms.ToolStripMenuItem _resume;
    private readonly DispatcherTimer _poll;
    private readonly DispatcherTimer _live = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _shutdown;
    private bool _allowClose;
    private AppearanceSettings _appliedAppearance = AppearanceSettings.Default;

    internal MainWindow(DesktopViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
        _model.OnOpenFromAvatar(() => _ = Dispatcher.BeginInvoke(new Action(RestoreWindow)));

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть Focus Assistant", null, (_, _) => RestoreWindow());
        _pause = new Forms.ToolStripMenuItem("Пауза", null, async (_, _) => await _model.TransitionAsync("pause"));
        _resume = new Forms.ToolStripMenuItem("Продолжить", null, async (_, _) => await _model.TransitionAsync("resume"));
        menu.Items.Add(_pause);
        menu.Items.Add(_resume);
        menu.Items.Add("Завершить приложение", null, async (_, _) => await ExitAsync());

        _tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            ContextMenuStrip = menu,
            Text = "Focus Assistant",
            Visible = true
        };
        _tray.DoubleClick += (_, _) => RestoreWindow();
        _model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(DesktopViewModel.FocusLabel) or nameof(DesktopViewModel.GazeLabel))
                return;
            if (_appliedAppearance != _model.Appearance)
            {
                _appliedAppearance = _model.Appearance;
                DesktopTheme.Apply(System.Windows.Application.Current.Resources, _appliedAppearance);
            }
            UpdateTray();
        };

        _poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _poll.Tick += async (_, _) => await _model.PollAsync();
        _live.Tick += (_, _) => _model.RefreshLiveLabel();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && !_shutdown)
                _live.Start();
            else
                _live.Stop();
        };
        Loaded += async (_, _) =>
        {
            await _model.InitializeAsync();
            Remember.IsChecked = _model.Settings.RememberLogin;
            _poll.Start();
        };
    }

    private void UpdateTray()
    {
        _pause.Enabled = _model.CanPause;
        _resume.Enabled = _model.CanResume;
        var activity = _model.MayCapture ? " · сбор разрешён" : "";
        _tray.Text = $"Focus Assistant · {_model.Session?.Status switch
        {
            SessionStatus.Active => "В работе",
            SessionStatus.Paused => "На паузе",
            _ => "Без активной сессии"
        }}{activity}";
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        var password = Password.Password;
        Password.Clear();
        await _model.SignInAsync(Email.Text, password, _model.Settings with { RememberLogin = Remember.IsChecked == true });
    }

    private async void Settings_Click(object sender, RoutedEventArgs e)
    {
        _poll.Stop();
        try
        {
            var dialog = new SettingsWindow(_model.Settings, _model.SignedIn, _model.Visibility, _model.Intensity) { Owner = this };
            if (dialog.ShowDialog() != true || dialog.Result is not { } settings)
                return;
            await _model.ApplySettingsAsync(settings);
            Remember.IsChecked = _model.Settings.RememberLogin;
            if (_model.SignedIn && (_model.Visibility != dialog.AvatarVisibility || _model.Intensity != dialog.Intensity))
                await _model.UpdateAvatarAsync(dialog.AvatarVisibility, dialog.Intensity);
        }
        finally
        {
            if (!_shutdown)
                _poll.Start();
        }
    }

    private async void Appearance_Click(object sender, RoutedEventArgs e)
    {
        _poll.Stop();
        try
        {
            var dialog = new AppearanceWindow(_model.Appearance) { Owner = this };
            if (dialog.ShowDialog() == true && dialog.Result is { } selected && selected != _model.Appearance)
                await _model.UpdateAppearanceAsync(selected);
        }
        finally
        {
            if (!_shutdown)
                _poll.Start();
        }
    }

    private void Register_Click(object sender, RoutedEventArgs e) => OpenWeb("register");
    private void Analytics_Click(object sender, RoutedEventArgs e) => OpenWeb("analytics");

    private void OpenWeb(string route)
    {
        try
        {
            var url = new Uri(_model.Settings.Dashboard, route);
            Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or ArgumentException)
        {
            Trace.TraceWarning("Browser launch failed: {0}", error.GetType().Name);
            System.Windows.MessageBox.Show(this, "Не удалось открыть браузер. Проверьте адрес в настройках.", "Focus Assistant");
        }
    }

    private async void Logout_Click(object sender, RoutedEventArgs e) => await _model.SignOutAsync();
    private async void Select_Click(object sender, RoutedEventArgs e) => await _model.SelectAsync();
    private async void Create_Click(object sender, RoutedEventArgs e) => await _model.CreateAsync();
    private async void Goal_Click(object sender, RoutedEventArgs e) => await _model.AddGoalAsync();
    private async void Start_Click(object sender, RoutedEventArgs e) => await _model.TransitionAsync("start");
    private async void Pause_Click(object sender, RoutedEventArgs e) => await _model.TransitionAsync("pause");
    private async void Resume_Click(object sender, RoutedEventArgs e) => await _model.TransitionAsync("resume");
    private async void ShowAvatar_Click(object sender, RoutedEventArgs e) => await _model.ShowAvatarAsync();
    private async void List_Click(object sender, RoutedEventArgs e) => await _model.RefreshAsync(1);
    private async void Back_Click(object sender, RoutedEventArgs e) => await _model.LoadPageAsync(-1);
    private async void Next_Click(object sender, RoutedEventArgs e) => await _model.LoadPageAsync(1);
    private async void Retry_Click(object sender, RoutedEventArgs e) => await _model.RetryAsync();

    private async void Finish_Click(object sender, RoutedEventArgs e)
    {
        if (_model.Session is not { } current)
            return;
        _poll.Stop();
        try
        {
            var dialog = new CompletionWindow(current.Goals) { Owner = this };
            if (dialog.ShowDialog() == true && dialog.Result is { } result && _model.Session?.Id == current.Id)
                await _model.CompleteAsync(result);
        }
        finally
        {
            if (!_shutdown)
                _poll.Start();
        }
    }

    private async void AllowActivity_Click(object sender, RoutedEventArgs e) => await ConfirmConsentAsync(camera: false,
        "Разрешить учёт количества нажатий, кликов, переключений окон и времени бездействия во время работы?");

    private async void AllowCamera_Click(object sender, RoutedEventArgs e) => await ConfirmConsentAsync(camera: true,
        "Разрешить использование камеры в активной сессии? Кадры обрабатываются на этом компьютере. На сервер передаются только сводные длительности.");

    private async Task ConfirmConsentAsync(bool camera, string message)
    {
        _poll.Stop();
        try
        {
            if (System.Windows.MessageBox.Show(this, message, "Focus Assistant", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                await _model.ConsentAsync(camera, enabled: true);
        }
        finally
        {
            if (!_shutdown)
                _poll.Start();
        }
    }

    private async void DenyActivity_Click(object sender, RoutedEventArgs e) => await _model.ConsentAsync(camera: false, enabled: false);
    private async void DenyCamera_Click(object sender, RoutedEventArgs e) => await _model.ConsentAsync(camera: true, enabled: false);
    private async void Gaze_Click(object sender, RoutedEventArgs e) => await _model.ToggleGazeAsync();
    private void Tray_Click(object sender, RoutedEventArgs e) => HideToTray();

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized && _model.Settings.MinimizeToTray)
            HideToTray();
    }

    private void HideToTray()
    {
        Hide();
        _tray.ShowBalloonTip(2500, "Focus Assistant в трее", _model.BackgroundStatus, Forms.ToolTipIcon.Info);
    }

    private void RestoreWindow()
    {
        if (_shutdown)
            return;
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_allowClose)
            return;
        e.Cancel = true;
        if (_model.Settings.MinimizeToTray && !_shutdown)
        {
            HideToTray();
            return;
        }
        _ = ExitAsync();
    }

    private async Task ExitAsync()
    {
        if (_shutdown)
            return;
        _shutdown = true;
        _live.Stop();
        _poll.Stop();
        IsEnabled = false;
        try { await _model.CloseAsync(); }
        catch (Exception error) { Trace.TraceWarning("Desktop shutdown: {0}", error.GetType().Name); }
        finally
        {
            _tray.ContextMenuStrip?.Dispose();
            _tray.Dispose();
            _allowClose = true;
            // Exit can be initiated inside the current Closing event.
            _ = Dispatcher.BeginInvoke(new Action(Close));
        }
    }
}
