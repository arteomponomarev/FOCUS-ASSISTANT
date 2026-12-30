using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Focus.Desktop.ViewModels;

namespace Focus.Desktop;

public partial class NewSessionWindow : Window
{
    private readonly DesktopViewModel _model;

    internal NewSessionWindow(DesktopViewModel model)
    {
        InitializeComponent();
        _model = model;
        DataContext = model;
        Profiles.SelectedValue = model.PickedProfile;
        if (Profiles.SelectedIndex < 0)
            Profiles.SelectedIndex = 0;
        ActivityBox.IsChecked = model.ActivityApproved;
        CameraBox.IsChecked = model.CameraApproved;
        ConsentNote.Text = "Selecting a box grants permission for your account and this PC. Clearing it disables collection for this session only. Camera estimates of presence and gaze help identify reading.";
        foreach (var goal in model.NewGoals.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            AddGoal(goal);
        Loaded += (_, _) => NameInput.Focus();
    }

    internal bool StartNow { get; private set; }
    internal bool Activity => ActivityBox.IsChecked == true;
    internal bool Camera => CameraBox.IsChecked == true;

    private void Add_Click(object sender, RoutedEventArgs e) => AddGoal("");

    private void AddGoal(string text)
    {
        if (GoalRows.Children.Count >= 100)
        {
            Error.Text = "Add up to 100 goals.";
            return;
        }
        var row = new DockPanel();
        var remove = new System.Windows.Controls.Button
        {
            Content = "×", ToolTip = "Remove goal", Margin = new Thickness(6, 4, 0, 8)
        };
        System.Windows.Automation.AutomationProperties.SetName(remove, "Remove goal");
        remove.Click += (_, _) => GoalRows.Children.Remove(row);
        DockPanel.SetDock(remove, Dock.Right);
        row.Children.Add(remove);
        var input = new System.Windows.Controls.TextBox { Text = text, MaxLength = 500 };
        System.Windows.Automation.AutomationProperties.SetName(input, "Goal");
        row.Children.Add(input);
        GoalRows.Children.Add(row);
        input.Focus();
    }

    private void Start_Click(object sender, RoutedEventArgs e) => Save(true);
    private void Plan_Click(object sender, RoutedEventArgs e) => Save(false);

    private void Save(bool start)
    {
        if (!int.TryParse(Minutes.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes)
            || minutes is < 1 or > 1440)
        {
            Error.Text = "Enter a duration from 1 to 1,440 minutes.";
            Minutes.Focus();
            return;
        }
        _model.NewGoals = string.Join("\n", GoalRows.Children.OfType<DockPanel>()
            .Select(row => ((System.Windows.Controls.TextBox)row.Children[1]).Text.Trim()));
        StartNow = start;
        DialogResult = true;
    }
}
