using System.Windows.Input;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Views.Settings;

public partial class DesktopPinPage : UserControl
{
    public DesktopPinPage() => InitializeComponent();

    private void Row_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is DesktopPinPageViewModel viewModel && viewModel.EditCommand.CanExecute(null))
        {
            viewModel.EditCommand.Execute(null);
        }
    }
}
