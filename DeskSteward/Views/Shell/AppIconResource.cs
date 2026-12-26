using System.IO;

namespace DeskSteward.Views.Shell;

/// <summary>Reads the application icon embedded in the assembly as a manifest resource.</summary>
public static class AppIconResource
{
    /// <summary>Manifest resource name; must match the LogicalName in DeskSteward.csproj.</summary>
    public const string ResourceName = "DeskSteward.Assets.app.ico";

    /// <summary>Opens the embedded app.ico, or returns null if the resource is missing.</summary>
    public static Stream? OpenStream() =>
        typeof(AppIconResource).Assembly.GetManifestResourceStream(ResourceName);
}
