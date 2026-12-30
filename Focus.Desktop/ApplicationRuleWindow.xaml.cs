using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using Focus.Desktop.Services;
using Focus.Desktop.ViewModels;
using Focus.Domain.Entities;
using Focus.Domain.Enums;

namespace Focus.Desktop;

public partial class ApplicationRuleWindow : Window
{
    private sealed record Choice(string Name, string Label);
    internal (Guid Profile, ProfileRule Rule)? Selection { get; private set; }

    internal ApplicationRuleWindow(ProfileChoice[] profiles, Guid? selected)
    {
        InitializeComponent();
        Profiles.ItemsSource = profiles;
        Profiles.SelectedValue = selected;
        if (Profiles.SelectedIndex < 0)
            Profiles.SelectedIndex = 0;
        Categories.ItemsSource = Enum.GetValues<ProcessCategory>();
        Categories.SelectedItem = ProcessCategory.Allowed;
        Refresh_Click(this, new RoutedEventArgs());
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (!Applications.IsEnabled)
            return;
        Applications.IsEnabled = false;
        Applications.ItemsSource = await Task.Run(OpenedApplications);
        Applications.IsEnabled = true;
        Applications.SelectedIndex = 0;
    }

    private static Choice[] OpenedApplications()
    {
        var choices = new Dictionary<string, Choice>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id == Environment.ProcessId || process.MainWindowHandle == IntPtr.Zero ||
                        !ProcessIdentity.TryNormalize(process.ProcessName, out var name) || name is null)
                        continue;
                    var title = process.MainModule?.FileVersionInfo.FileDescription;
                    choices[name] = new(name, string.IsNullOrWhiteSpace(title) ? name : $"{title} · {name}");
                }
                catch (Exception error) when (error is InvalidOperationException or Win32Exception or NotSupportedException)
                {
                    // A process may have exited or may be protected by Windows.
                    Trace.TraceInformation("Application lookup skipped: {0}", error.GetType().Name);
                }
            }
        }
        return choices.Values.OrderBy(item => item.Label).ToArray();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (Applications.SelectedItem is Choice choice && Profiles.SelectedValue is Guid profile &&
            Categories.SelectedItem is ProcessCategory category)
        {
            Selection = (profile, new ProfileRule(choice.Name, category));
            DialogResult = true;
        }
    }
}
