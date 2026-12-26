using System.Windows;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.ViewModels.Settings;
// Both WPF and WinForms are referenced.
using MessageBox = System.Windows.MessageBox;

namespace WindowsMetrics.Views.Settings;

public partial class StartupAppDialog : Window
{
    private readonly StartupAppEditViewModel _viewModel;

    public StartupAppDialog(StartupAppEditViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Closed += (_, _) => _viewModel.IsClosed = true;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.TryAccept(out string? error))
        {
            DialogResult = true;
            return;
        }
        if (error is not null)
        {
            MessageBox.Show(this, error, UiStrings.Settings_Title);
        }
    }
}
