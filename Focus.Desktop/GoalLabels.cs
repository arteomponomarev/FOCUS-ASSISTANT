using System.Globalization;
using System.Windows.Data;
using Focus.Domain.Enums;

namespace Focus.Desktop;

public sealed class GoalLabels : IValueConverter
{
    public static GoalLabels Converter { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        GoalStatus.Completed => "выполнена",
        GoalStatus.PartiallyCompleted => "частично выполнена",
        GoalStatus.NotCompleted => "не выполнена",
        _ => "ожидает оценки"
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
