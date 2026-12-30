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
    private readonly System.Drawing.Icon _icon;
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

        _model.OnReviewFromAvatar(id => _ = Dispatcher.BeginInvoke(new Action(async () =>
        {
            if (_model.Session?.Id == id && !_shutdown && !_reviewing)
            {
                RestoreWindow();
                await ReviewAsync(id);
            }
        })));

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Focus Assistant", null, (_, _) => RestoreWindow());
        _pause = new Forms.ToolStripMenuItem("Pause", null, async (_, _) => await _model.TransitionAsync("pause"));
        _resume = new Forms.ToolStripMenuItem("Resume", null, async (_, _) => await _model.TransitionAsync("resume"));
        menu.Items.Add(_pause);
        menu.Items.Add(_resume);
        menu.Items.Add("Exit Focus Assistant", null, async (_, _) => await ExitAsync());

        _icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)
            ?? throw new InvalidOperationException("Application icon missing.");
        _tray = new Forms.NotifyIcon
        {
            Icon = _icon,
            ContextMenuStrip = menu,
            Text = "Focus Assistant",
            Visible = true
        };
        _tray.DoubleClick += (_, _) => RestoreWindow();
        _model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(DesktopViewModel.FocusLabel) or nameof(DesktopViewModel.GazeLabel) or nameof(DesktopViewModel.SessionTime))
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
        var activity = _model.MayCapture ? " · tracking allowed" : "";
        _tray.Text = $"Focus Assistant · {_model.Session?.Status switch
        {
            SessionStatus.Active => "Active",
            SessionStatus.Paused => "Paused",
            _ => "No active session"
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
            var dialog = new SettingsWindow(_model.Settings, _model.SignedIn, _model.Visibility, _model.Intensity, _model.AvatarId) { Owner = this, DataContext = _model };
            if (dialog.ShowDialog() != true || dialog.Result is not { } settings)
                return;
            await _model.ApplySettingsAsync(settings);
            Remember.IsChecked = _model.Settings.RememberLogin;
            if (_model.SignedIn && (_model.Visibility != dialog.AvatarVisibility || _model.Intensity != dialog.Intensity || _model.AvatarId != dialog.AvatarId))
                await _model.UpdateAvatarAsync(dialog.AvatarVisibility, dialog.Intensity, dialog.AvatarId);
        }
        finally
        {
            if (!_shutdown)
                _poll.Start();
        }
    }

    private void Register_Click(object sender, RoutedEventArgs e) => OpenWeb("register");
    private void Analytics_Click(object sender, RoutedEventArgs e) => OpenWeb("dashboard");
    private void Analysis_Click(object sender, RoutedEventArgs e)
    {
        if (_model.Session is { } session)
            OpenWeb($"sessions/{session.Id:D}");
    }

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
            System.Windows.MessageBox.Show(this, "Could not open the browser. Check the address in Settings.", "Focus Assistant");
        }
    }

    private async void Select_Click(object sender, RoutedEventArgs e)
    {
        var picker = new SessionPicker(_model) { Owner = this };
        if (picker.ShowDialog() == true)
            await _model.SelectAsync();
    }

    private async void Recent_Click(object sender, RoutedEventArgs e)
    {
        _model.Picked = (Guid)((System.Windows.Controls.Button)sender).Tag;
        await _model.SelectAsync();
    }

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        if (_model.IsActive && System.Windows.MessageBox.Show(this,
            "Your current session will pause before the new one is created. Continue?",
            "Focus Assistant", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            return;
        var dialog = new NewSessionWindow(_model) { Owner = this };
        if (dialog.ShowDialog() != true)
            return;
        if (_model.IsActive)
        {
            await _model.TransitionAsync("pause");
            if (!_model.IsPaused)
                return;
        }
        await _model.CreateAsync(dialog.StartNow, dialog.Activity, dialog.Camera);
    }

    private async void Goal_Click(object sender, RoutedEventArgs e) => await _model.AddGoalAsync();
    private async void Start_Click(object sender, RoutedEventArgs e) => await _model.TransitionAsync("start");
    private async void Pause_Click(object sender, RoutedEventArgs e) => await _model.TransitionAsync("pause");
    private async void Resume_Click(object sender, RoutedEventArgs e) => await _model.TransitionAsync("resume");
    private async void ShowAvatar_Click(object sender, RoutedEventArgs e) => await _model.ShowAvatarAsync();
    private async void List_Click(object sender, RoutedEventArgs e) => await _model.RefreshAsync(1);

    private bool _reviewing;

    private async void Finish_Click(object sender, RoutedEventArgs e)
    {
        if (_model.Session is { } current)
            await ReviewAsync(current.Id);
    }

    private async Task ReviewAsync(Guid id)
    {
        if (_reviewing || !_model.CanComplete || _model.Session?.Id != id || !IsEnabled)
            return;
        _reviewing = true;
        var wasActive = _model.IsActive;
        _poll.Stop();
        try
        {
            await _model.BeginReviewAsync(id);
            if (!_model.Reviewing(id) || _model.Session is not { } session)
                return;
            var dialog = new CompletionWindow(session.Goals) { Owner = this };
            dialog.SetHeader(session.DisplayTitle, _model.SessionTime);
            dialog.Submit = async result =>
            {
                if (!_model.Reviewing(id))
                    return "The session status changed. Refresh the list.";
                await _model.CompleteAsync(result);
                return _model.Session?.Id == id && _model.IsCompleted ? null : _model.Message;
            };
            if (dialog.ShowDialog() != true)
                await _model.EndReviewAsync(id, wasActive);
        }
        finally
        {
            _reviewing = false;
            if (!_shutdown)
                _poll.Start();
        }
    }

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
        _tray.ShowBalloonTip(2500, "Focus Assistant is in the system tray", _model.BackgroundStatus, Forms.ToolTipIcon.Info);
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

    internal void RequestUpdateExit()
    {
        if (!_shutdown && !_reviewing && !_model.Busy && IsEnabled)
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
            _icon.Dispose();
            _allowClose = true;
            // Exit can be initiated inside the current Closing event.
            _ = Dispatcher.BeginInvoke(new Action(Close));
        }
    }
}
