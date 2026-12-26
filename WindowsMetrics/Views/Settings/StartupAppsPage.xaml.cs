using System.Windows.Input;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Views.Settings;

public partial class StartupAppsPage : UserControl
{
    public StartupAppsPage() => InitializeComponent();

    private void Row_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is StartupAppsPageViewModel viewModel && viewModel.EditCommand.CanExecute(null))
        {
            viewModel.EditCommand.Execute(null);
        }
    }
}
