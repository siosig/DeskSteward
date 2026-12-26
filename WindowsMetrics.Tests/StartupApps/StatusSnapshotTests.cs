using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Tests.StartupApps;

public sealed class StatusSnapshotTests
{
    [Fact]
    public void Empty_ReturnsNotRun() =>
        Assert.Equal(StartupAppState.NotRun, StartupAppStatusSnapshot.Empty.GetState("app.exe"));

    [Fact]
    public void With_ReturnsNewSnapshotAndKeepsOriginal()
    {
        StartupAppStatusSnapshot first = StartupAppStatusSnapshot.Empty.With("app.exe", StartupAppState.Waiting);
        StartupAppStatusSnapshot second = first.With("app.exe", StartupAppState.Placed);

        Assert.NotSame(first, second);
        Assert.Equal(StartupAppState.Waiting, first.GetState("app.exe"));
        Assert.Equal(StartupAppState.Placed, second.GetState("app.exe"));
        Assert.Equal(StartupAppState.NotRun, StartupAppStatusSnapshot.Empty.GetState("app.exe"));
    }

    [Fact]
    public void Keys_AreCaseInsensitive()
    {
        StartupAppStatusSnapshot snapshot = StartupAppStatusSnapshot.Empty
            .With("App.exe", StartupAppState.Launched)
            .With("APP.EXE", StartupAppState.AlreadyRunning);

        Assert.Equal(StartupAppState.AlreadyRunning, snapshot.GetState("app.exe"));
    }
}
