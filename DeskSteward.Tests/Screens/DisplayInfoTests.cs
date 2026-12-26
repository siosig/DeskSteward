using DeskSteward.Infrastructure.Interop;
using DeskSteward.Infrastructure.Screens;
using DeskSteward.Models.Screens;

namespace DeskSteward.Tests.Screens;

// Verify only invariants that do not depend on the real monitor setup (resolution, DPI, count).
public sealed class DisplayInfoTests
{
    [Fact]
    public void GetMonitors_Always_ReturnsValidGeometry()
    {
        IReadOnlyList<MonitorInfo> monitors = new DisplayInfo().GetMonitors();

        Assert.NotEmpty(monitors);
        foreach (MonitorInfo m in monitors)
        {
            Assert.True(m.Width > 0, $"Width={m.Width}");
            Assert.True(m.Height > 0, $"Height={m.Height}");
            Assert.True(m.WorkRect.Width > 0, $"WorkRect.Width={m.WorkRect.Width}");
            Assert.True(m.WorkRect.Height > 0, $"WorkRect.Height={m.WorkRect.Height}");
            Assert.True(m.DpiX >= 96u, $"DpiX={m.DpiX}");
            Assert.True(m.DpiY >= 96u, $"DpiY={m.DpiY}");
        }
    }

    [Fact]
    public void GetMonitors_Always_FlagsAtMostOnePrimary()
    {
        int primaryCount = new DisplayInfo().GetMonitors().Count(m => m.IsPrimary);

        Assert.True(primaryCount is 0 or 1, $"primaryCount={primaryCount}");
    }

    [Fact]
    public void GetPrimaryMonitor_Always_ReturnsValidGeometry()
    {
        MonitorInfo primary = Primary();

        Assert.True(primary.WorkRect.Width > 0, $"WorkRect.Width={primary.WorkRect.Width}");
        Assert.True(primary.WorkRect.Height > 0, $"WorkRect.Height={primary.WorkRect.Height}");
        Assert.True(primary.DpiX >= 96u, $"DpiX={primary.DpiX}");
        Assert.True(primary.DpiY >= 96u, $"DpiY={primary.DpiY}");
    }

    [Fact]
    public void GetPrimaryMonitor_PrimaryFlagged_ReturnsPrimaryEntry()
    {
        bool anyPrimary = new DisplayInfo().GetMonitors().Any(m => m.IsPrimary);

        MonitorInfo primary = Primary();

        if (anyPrimary)
        {
            Assert.True(primary.IsPrimary);
        }
    }

    [Fact]
    public void GetPrimaryMonitor_NoneFlagged_FallsBackToFirst()
    {
        IReadOnlyList<MonitorInfo> monitors = new DisplayInfo().GetMonitors();
        if (monitors.Any(m => m.IsPrimary))
        {
            // The fallback path cannot be verified on a real machine that has a monitor with the flag set.
            return;
        }

        Assert.Equal(monitors[0], new DisplayInfo().GetPrimaryMonitor());
    }

    [Fact]
    public void GetDpiForPoint_PrimaryCenter_MatchesPrimaryDpi()
    {
        // GetMonitors returns Per-Monitor V2 coordinates, so look up with the same awareness.
        using var _ = DpiAwarenessScope.EnterPerMonitorV2();
        MonitorInfo primary = Primary();

        uint dpi = DisplayInfo.GetDpiForPoint(new System.Drawing.Point(primary.CenterX, primary.CenterY));

        Assert.Equal(primary.DpiX, dpi);
    }

    [Fact]
    public void GetDpiForPoint_FarOffScreen_UsesNearestMonitor()
    {
        uint dpi = DisplayInfo.GetDpiForPoint(new System.Drawing.Point(-99999, -99999));

        Assert.True(dpi >= 96u, $"dpi={dpi}");
    }

    [Fact]
    public void GetMonitors_WithDevicePath_HasIdentityKeyAndDevicePathFormat()
    {
        IReadOnlyList<MonitorInfo> monitors = new DisplayInfo().GetMonitors(includeDevicePath: true);

        Assert.NotEmpty(monitors);
        foreach (MonitorInfo m in monitors)
        {
            Assert.False(string.IsNullOrEmpty(m.IdentityKey));
            Assert.True(m.DevicePath.Length == 0 || m.DevicePath.StartsWith(@"\\?\", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void GetMonitors_WithoutDevicePath_LeavesDevicePathEmpty()
    {
        foreach (MonitorInfo m in new DisplayInfo().GetMonitors())
        {
            Assert.Equal(string.Empty, m.DevicePath);
        }
    }

    private static MonitorInfo Primary() =>
        new DisplayInfo().GetPrimaryMonitor() ?? throw new InvalidOperationException("No monitor was found.");
}
