using System.Windows.Input;
using DeskSteward.ViewModels.Settings;

namespace DeskSteward.Views.Settings;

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
