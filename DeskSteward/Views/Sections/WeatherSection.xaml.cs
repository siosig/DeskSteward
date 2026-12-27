using System.Windows.Navigation;
using DeskSteward.Views.Shell;

namespace DeskSteward.Views.Sections;

public partial class WeatherSection : UserControl
{
    public WeatherSection() => InitializeComponent();

    private void Link_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        ExternalLink.Open(e.Uri);
        e.Handled = true;
    }
}
