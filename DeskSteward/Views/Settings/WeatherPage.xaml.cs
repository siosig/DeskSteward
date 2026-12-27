using System.Windows.Navigation;
using DeskSteward.Views.Shell;

namespace DeskSteward.Views.Settings;

public partial class WeatherPage : UserControl
{
    public WeatherPage() => InitializeComponent();

    private void Link_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        ExternalLink.Open(e.Uri);
        e.Handled = true;
    }
}
