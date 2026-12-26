using System.Drawing;
using WindowsMetrics.Models.Screens;
using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Tests.StartupApps;

public sealed class PlacementRulesTests
{
    private static readonly MonitorInfo Primary = new(
        new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1040), IsPrimary: true);

    private static readonly MonitorInfo Secondary = new(
        new Rectangle(1920, 0, 1920, 1080), new Rectangle(1980, 30, 1860, 1050), IsPrimary: false);

    private static readonly MonitorInfo[] Monitors = [Primary, Secondary];

    private static readonly WindowPlacement Saved = new()
    {
        Desktop = 2,
        X = 100,
        Y = 100,
        Width = 800,
        Height = 600,
        State = WindowShowState.Normal,
    };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Resolve_SkipsDesktopWhenNotEnoughDesktops(int desktopCount)
    {
        (WindowPlacement target, bool skipped) = PlacementRules.Resolve(Saved, desktopCount, Monitors);

        Assert.Equal(0, target.Desktop);
        Assert.True(skipped);
        Assert.Equal(Saved.Bounds, target.Bounds);
        Assert.Equal(Saved.State, target.State);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(2, 3)]
    [InlineData(0, 0)]
    public void Resolve_KeepsDesktopWhenAvailableOrUnspecified(int desktop, int desktopCount)
    {
        (WindowPlacement target, bool skipped) =
            PlacementRules.Resolve(Saved with { Desktop = desktop }, desktopCount, Monitors);

        Assert.Equal(desktop, target.Desktop);
        Assert.False(skipped);
    }

    [Fact]
    public void Resolve_FitsBoundsIntoMonitors()
    {
        (WindowPlacement target, _) = PlacementRules.Resolve(Saved with { X = 5000 }, 2, Monitors);

        Assert.Equal(new Rectangle(3040, 100, 800, 600), target.Bounds);
    }

    [Theory]
    [InlineData(-768, -568)]
    [InlineData(100, 100)]
    public void FitToMonitors_KeepsBoundsOverlappingAtLeast32(int x, int y)
    {
        Rectangle bounds = new(x, y, 800, 600);

        Assert.Equal(bounds, PlacementRules.FitToMonitors(bounds, Monitors));
    }

    [Theory]
    [InlineData(-769, 100, 0, 100)]
    [InlineData(100, -569, 100, 0)]
    [InlineData(100, 3000, 100, 440)]
    public void FitToMonitors_MovesBoundsIntoNearestWorkRect(int x, int y, int expectedX, int expectedY)
    {
        Rectangle result = PlacementRules.FitToMonitors(new Rectangle(x, y, 800, 600), Monitors);

        Assert.Equal(new Rectangle(expectedX, expectedY, 800, 600), result);
    }

    [Fact]
    public void FitToMonitors_ShrinksToWorkRect()
    {
        Rectangle result = PlacementRules.FitToMonitors(new Rectangle(6000, 0, 3000, 2000), Monitors);

        Assert.Equal(Secondary.WorkRect, result);
    }

    [Fact]
    public void FitToMonitors_KeepsBoundsWithoutMonitors()
    {
        Rectangle bounds = new(9000, 9000, 10, 10);

        Assert.Equal(bounds, PlacementRules.FitToMonitors(bounds, []));
    }

    [Theory]
    [InlineData(102, 98, 802, 598, WindowShowState.Normal, true)]
    [InlineData(103, 100, 800, 600, WindowShowState.Normal, false)]
    [InlineData(100, 97, 800, 600, WindowShowState.Normal, false)]
    [InlineData(100, 100, 803, 600, WindowShowState.Normal, false)]
    [InlineData(100, 100, 800, 597, WindowShowState.Normal, false)]
    [InlineData(100, 100, 800, 600, WindowShowState.Maximized, false)]
    public void BoundsAndStateMatch_AllowsTwoPixels(
        int x, int y, int width, int height, WindowShowState state, bool expected)
    {
        WindowObservation current = new(new Rectangle(x, y, width, height), state, 1, false);

        Assert.Equal(expected, PlacementRules.BoundsAndStateMatch(current, Saved));
    }

    [Theory]
    [InlineData(0, 1, false, true)]
    [InlineData(2, 1, true, true)]
    [InlineData(2, 2, false, true)]
    [InlineData(2, 1, false, false)]
    public void DesktopMatches_FollowsRules(int targetDesktop, int currentDesktop, bool onAll, bool expected)
    {
        WindowObservation current = new(Saved.Bounds, WindowShowState.Normal, currentDesktop, onAll);

        Assert.Equal(expected, PlacementRules.DesktopMatches(current, Saved with { Desktop = targetDesktop }));
    }

    [Fact]
    public void WorkspaceOffset_UsesNearestMonitor()
    {
        Assert.Equal(new Point(60, 30), PlacementRules.WorkspaceOffset(new Rectangle(2500, 100, 400, 300), Monitors));
        Assert.Equal(Point.Empty, PlacementRules.WorkspaceOffset(new Rectangle(100, 100, 400, 300), Monitors));
    }

    [Fact]
    public void WorkspaceOffset_IsZeroWithoutMonitors() =>
        Assert.Equal(Point.Empty, PlacementRules.WorkspaceOffset(new Rectangle(2500, 100, 400, 300), []));

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 0)]
    public void ToPlacement_ConvertsObservation(bool onAll, int expectedDesktop)
    {
        WindowObservation observation = new(new Rectangle(1, 2, 3, 4), WindowShowState.Minimized, 3, onAll);

        WindowPlacement expected = new()
        {
            Desktop = expectedDesktop,
            X = 1,
            Y = 2,
            Width = 3,
            Height = 4,
            State = WindowShowState.Minimized,
        };
        Assert.Equal(expected, PlacementRules.ToPlacement(observation));
    }
}
