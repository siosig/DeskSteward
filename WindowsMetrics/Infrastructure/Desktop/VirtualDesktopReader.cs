using Microsoft.Win32;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.Infrastructure.Desktop;

/// <summary>
/// Reads the current virtual desktop from Explorer's registry values. The layout is undocumented,
/// so anything unexpected yields null instead of an error.
/// </summary>
public sealed class VirtualDesktopReader(string regPath = VirtualDesktopReader.DefaultRegPath) : IVirtualDesktopReader
{
    public const string DefaultRegPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";

    private const int GuidSize = 16;

    /// <summary>Name of the current virtual desktop, or null when it cannot be determined.</summary>
    public string? ReadCurrentName()
    {
        using var key = Registry.CurrentUser.OpenSubKey(regPath);
        if (key?.GetValue("CurrentVirtualDesktop") is not byte[] { Length: GuidSize } current ||
            key.GetValue("VirtualDesktopIDs") is not byte[] ids)
        {
            return null;
        }

        var position = ids.Chunk(GuidSize).TakeWhile(id => !id.SequenceEqual(current)).Count();
        if (position == ids.Length / GuidSize) return null;

        using var desktop = key.OpenSubKey($@"Desktops\{new Guid(current):B}");
        return desktop?.GetValue("Name") is string name && !string.IsNullOrWhiteSpace(name)
            ? name
            : $"デスクトップ {position + 1}";
    }
}
