using System.Windows;
using System.Windows.Input;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.ViewModels.Settings;
// Both WPF and WinForms are referenced.
using ListBox = System.Windows.Controls.ListBox;
using MessageBox = System.Windows.MessageBox;

namespace WindowsMetrics.Views.Settings;

public partial class DesktopPinRuleDialog : Window
{
    private readonly DesktopPinRuleEditViewModel _viewModel;

    public DesktopPinRuleDialog(DesktopPinRuleEditViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void Suggestion_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBox { SelectedItem: string name })
        {
            _viewModel.ProcessName = name;
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.TryAccept(out string? error))
        {
            DialogResult = true;
            return;
        }
        MessageBox.Show(this, error, UiStrings.Settings_Title);
    }
}
