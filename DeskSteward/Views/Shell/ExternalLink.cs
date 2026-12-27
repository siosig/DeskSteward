using System.ComponentModel;
using System.Diagnostics;

namespace DeskSteward.Views.Shell;

/// <summary>Opens a fixed link with the default app of Windows.</summary>
internal static class ExternalLink
{
    public static void Open(Uri uri)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // No app is associated with the link; the window stays usable.
        }
    }
}
