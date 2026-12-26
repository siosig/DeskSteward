using System.Windows.Input;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Views.Settings;

public partial class PriorityPage : UserControl
{
    public PriorityPage() => InitializeComponent();

    private void Row_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PriorityPageViewModel viewModel && viewModel.EditCommand.CanExecute(null))
        {
            viewModel.EditCommand.Execute(null);
        }
    }
}
