using System.Globalization;
using System.Windows.Data;
using Focus.Domain.Enums;

namespace Focus.Desktop;

public sealed class GoalLabels : IValueConverter
{
    public static GoalLabels Converter { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        GoalStatus.Completed => "Completed",
        GoalStatus.PartiallyCompleted => "Partially completed",
        GoalStatus.NotCompleted => "Not completed",
        _ => "Pending"
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
