using System.Windows.Input;
using DeskSteward.ViewModels.Settings;

namespace DeskSteward.Views.Settings;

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
