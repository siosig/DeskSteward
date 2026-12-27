namespace DeskSteward.DependencySetup;

internal sealed class PawnIoItem(IInstalledSoftware software)
{
    private const string Item = "PawnIO";

    public ItemResult Check() =>
        software.GetPawnIoVersion() is { } version && version >= Requirements.MinimumPawnIoVersion
            ? new ItemResult(Item, ItemStatus.Ready, "Installed.")
            : new ItemResult(Item, ItemStatus.Failed, "It is not installed.", SetupRemedies.CheckDownload);
}
