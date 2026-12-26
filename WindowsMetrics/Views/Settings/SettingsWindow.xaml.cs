using System.Windows;
using System.Windows.Media.Imaging;
using WindowsMetrics.ViewModels.Settings;
using WindowsMetrics.Views.Shell;

namespace WindowsMetrics.Views.Settings;

public partial class SettingsWindow : Window
{
    private readonly SettingsWindowViewModel _viewModel;

    public SettingsWindow(SettingsWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        using (var iconStream = AppIconResource.OpenStream())
        {
            if (iconStream is not null)
            {
                Icon = BitmapFrame.Create(iconStream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
        }

        viewModel.CloseRequested += Close;
        Closed += (_, _) =>
        {
            viewModel.CloseRequested -= Close;
            viewModel.Dispose();
        };
    }

    /// <summary>Reads the current settings into the tabs. Call before showing.</summary>
    public void Initialize() => _viewModel.Initialize();

    // IsCancel closes only windows shown with ShowDialog.
    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
}
