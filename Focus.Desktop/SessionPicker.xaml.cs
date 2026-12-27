using System.Windows;
using Focus.Desktop.ViewModels;

namespace Focus.Desktop;

public partial class SessionPicker : Window
{
    private readonly DesktopViewModel _model;

    internal SessionPicker(DesktopViewModel model)
    {
        InitializeComponent();
        DataContext = _model = model;
    }

    private void Select_Click(object sender, RoutedEventArgs e)
    {
        if (Rows.SelectedItem is not null)
            DialogResult = true;
    }

    private async void Back_Click(object sender, RoutedEventArgs e) => await _model.LoadPageAsync(-1);
    private async void Next_Click(object sender, RoutedEventArgs e) => await _model.LoadPageAsync(1);
}
