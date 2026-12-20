using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Focus.Desktop.Services;
using Focus.Domain.Enums;

namespace Focus.Desktop;

public partial class CompletionWindow : Window
{
    private sealed record Choice(GoalStatus Value, string Label);

    private static readonly Choice[] Outcomes =
    [
        new(GoalStatus.Pending, "Оставить без оценки"),
        new(GoalStatus.Completed, "Выполнена"),
        new(GoalStatus.PartiallyCompleted, "Частично выполнена"),
        new(GoalStatus.NotCompleted, "Не выполнена")
    ];

    private readonly Dictionary<Guid, ComboBox> _goals = new();

    internal CompletionWindow(Goal[] goals)
    {
        InitializeComponent();
        Concentration.ItemsSource = Enumerable.Range(1, 5);
        Productivity.ItemsSource = Enumerable.Range(1, 5);

        foreach (var goal in goals)
        {
            GoalRows.Children.Add(new TextBlock { Text = goal.Description });
            var box = new ComboBox
            {
                ItemsSource = Outcomes,
                SelectedValuePath = nameof(Choice.Value),
                DisplayMemberPath = nameof(Choice.Label),
                SelectedValue = goal.Status
            };
            AutomationProperties.SetName(box, goal.Description);
            _goals.Add(goal.Id, box);
            GoalRows.Children.Add(box);
        }
    }

    internal Completion? Result { get; private set; }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (Concentration.SelectedItem is not int concentration || Productivity.SelectedItem is not int productivity)
        {
            Error.Text = "Оцените концентрацию и продуктивность.";
            return;
        }

        var outcomes = _goals.Where(goal => goal.Value.SelectedValue is GoalStatus and not GoalStatus.Pending)
            .Select(goal => new GoalOutcome(goal.Key, (GoalStatus)goal.Value.SelectedValue)).ToArray();
        Result = new Completion(concentration, productivity, Reflection.Text.Trim(), outcomes);
        DialogResult = true;
    }
}
