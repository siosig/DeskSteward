using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using DeskSteward.Models;
using DeskSteward.Models.Localization;

namespace DeskSteward.ViewModels;

/// <summary>Shows the connection state of all providers together.</summary>
public sealed partial class ConnectionViewModel : ObservableObject
{
    [ObservableProperty]
    public partial ConnectionState State { get; private set; } = ConnectionState.AllOffline;

    [ObservableProperty]
    public partial string Tooltip { get; private set; } = string.Empty;

    public void Apply(IReadOnlyDictionary<MetricsProvider, ProviderHealth> states)
    {
        if (states.Count == 0)
        {
            State = ConnectionState.AllOffline;
            Tooltip = string.Empty;
            return;
        }

        var onlineCount = states.Values.Count(h => h.IsOnline);
        State = onlineCount == states.Count
            ? ConnectionState.AllOnline
            : onlineCount == 0
                ? ConnectionState.AllOffline
                : ConnectionState.Degraded;

        Tooltip = string.Join(Environment.NewLine,
            states.OrderBy(kv => kv.Key).Select(kv => FormatProviderLine(kv.Key, kv.Value)));
    }

    private static string FormatProviderLine(MetricsProvider provider, ProviderHealth health)
    {
        var name = ProviderDisplayName(provider);
        if (health.IsOnline)
            return Format(UiStrings.Connection_Online, name, health.LastSuccess);
        if (health.OfflineSince is null)
            return Format(UiStrings.Connection_Connecting, name);

        var reason = string.IsNullOrEmpty(health.LastError) ? string.Empty : $" ({health.LastError})";
        return Format(UiStrings.Connection_Offline, name, health.OfflineSince, reason);
    }

    private static string Format(string format, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(format), args);

    private static string ProviderDisplayName(MetricsProvider provider) => provider switch
    {
        MetricsProvider.WindowsExporter => "windows_exporter",
        MetricsProvider.LibreHardwareMonitor => "LibreHardwareMonitor",
        _ => provider.ToString(),
    };
}
