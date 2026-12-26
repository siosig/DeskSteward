using System.Windows.Input;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Views.Settings;

public partial class HotkeysPage : UserControl
{
    public HotkeysPage() => InitializeComponent();

    private void Row_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is HotkeysPageViewModel viewModel && viewModel.EditCommand.CanExecute(null))
        {
            viewModel.EditCommand.Execute(null);
        }
    }
}
