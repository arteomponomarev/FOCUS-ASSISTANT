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
        ConsentNote.Text = "Включение разрешает сбор в аккаунте и на этом ПК. Снятие галочки действует только для этой сессии. Камера оценивает присутствие и взгляд для распознавания чтения.";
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
            Error.Text = "Можно добавить до 100 целей.";
            return;
        }
        var row = new DockPanel();
        var remove = new System.Windows.Controls.Button
        {
            Content = "×", ToolTip = "Удалить цель", Margin = new Thickness(6, 4, 0, 8)
        };
        System.Windows.Automation.AutomationProperties.SetName(remove, "Удалить цель");
        remove.Click += (_, _) => GoalRows.Children.Remove(row);
        DockPanel.SetDock(remove, Dock.Right);
        row.Children.Add(remove);
        var input = new System.Windows.Controls.TextBox { Text = text, MaxLength = 500 };
        System.Windows.Automation.AutomationProperties.SetName(input, "Цель");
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
            Error.Text = "Укажите от 1 до 1440 минут.";
            Minutes.Focus();
            return;
        }
        _model.NewGoals = string.Join("\n", GoalRows.Children.OfType<DockPanel>()
            .Select(row => ((System.Windows.Controls.TextBox)row.Children[1]).Text.Trim()));
        StartNow = start;
        DialogResult = true;
    }
}
