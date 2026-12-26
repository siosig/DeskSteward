using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Abstractions.Features;

namespace WindowsMetrics.ViewModels.Settings;

public sealed partial class StartupAppRow(string program, string enabled, string placement) : ObservableObject
{
    public string Program { get; } = program;

    public string Enabled { get; } = enabled;

    public string Placement { get; } = placement;

    [ObservableProperty]
    public partial string Result { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsFailed { get; set; }
}

/// <summary>The Startup apps tab: the switch and the programs to launch.</summary>
public sealed class StartupAppsPageViewModel(IFeatureHost host, ISettingsDialogs dialogs)
    : ListPageViewModel<StartupApp, StartupAppRow>
{
    protected override int MaxItems => FeatureLimits.MaxStartupApps;

    public override void Load(FeatureSettings snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        IsFeatureEnabled = snapshot.Features.StartupApps;
        ResetItems(snapshot.StartupApps.Select(app => app.Clone()));
    }

    public override Action<FeatureSettings> CaptureEdit()
    {
        bool isEnabled = IsFeatureEnabled;
        StartupApp[] apps = [.. Items.Select(app => app.Clone())];
        return settings =>
        {
            settings.Features.StartupApps = isEnabled;
            settings.StartupApps = [.. apps.Select(app => app.Clone())];
        };
    }

    /// <summary>Updates the result column and the failed rows. Call on the UI thread.</summary>
    public void UpdateStatus()
    {
        for (int i = 0; i < Math.Min(Rows.Count, Items.Count); i++)
        {
            ShowStatus(Rows[i], Items[i]);
        }
    }

    protected override StartupApp? CreateItem() =>
        dialogs.EditStartupApp(null, [.. Items.Select(app => app.ExePath)], host.CapturePlacementAsync);

    protected override StartupApp? EditItem(StartupApp existing) =>
        dialogs.EditStartupApp(
            existing,
            [.. Items.Where(app => !ReferenceEquals(app, existing)).Select(app => app.ExePath)],
            host.CapturePlacementAsync);

    protected override StartupAppRow ToRow(StartupApp item)
    {
        var row = new StartupAppRow(
            item.ExeFileName(),
            item.IsEnabled ? "○" : string.Empty,
            StartupAppText.ForPlacement(item.Placement));
        ShowStatus(row, item);
        return row;
    }

    protected override void OnLimitReached() => dialogs.ShowMessage(UiStrings.StartupApps_LimitReached);

    private void ShowStatus(StartupAppRow row, StartupApp app)
    {
        StartupAppState state = host.StartupAppStatus.GetState(app.ExeFileName());
        row.Result = app.IsEnabled ? StartupAppText.ForState(state) : "—";
        row.IsFailed = app.IsEnabled && StartupAppText.IsFailure(state);
    }
}
