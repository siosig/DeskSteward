namespace DeskSteward.DependencySetup;

internal sealed class RuntimeItem(IInstalledSoftware software)
{
    private const string Item = ".NET 11 Desktop Runtime";

    public ItemResult Check()
    {
        // Prerelease folder names carry a suffix, which Version does not parse.
        var found = software.GetDesktopRuntimeVersions()
            .Any(v => Version.TryParse(v, out var version) && version.Major == Requirements.DesktopRuntimeMajor);
        return found
            ? new ItemResult(Item, ItemStatus.Ready, "Installed.")
            : new ItemResult(Item, ItemStatus.Failed, "It is not installed.", SetupRemedies.CheckDownload);
    }
}
