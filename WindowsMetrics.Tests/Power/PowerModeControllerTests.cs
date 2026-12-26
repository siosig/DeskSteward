using System.IO;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Power;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Power;

public sealed class PowerModeControllerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "wm_power_" + Guid.NewGuid().ToString("N"));
    private readonly CallLog _log = new();
    private readonly PowerModeBackup _backup;
    private readonly PowerModeController _controller;
    private bool _indicatorEnabled = true;

    public PowerModeControllerTests()
    {
        _backup = new PowerModeBackup(_directory, TimeProvider.System);
        _controller = new PowerModeController(
            new FakePowerModeService(_log),
            _backup,
            new FakeIndicatorWindow(_log),
            () => _indicatorEnabled,
            body => _log.Add($"notify({body})"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Set_BacksUpCurrentModeThenSetsAndRefreshes()
    {
        _controller.Set(PowerMode.BestPowerEfficiency);

        Assert.True(_backup.TryLoad(out PowerMode saved));
        Assert.Equal(PowerMode.Balanced, saved);
        Assert.Equal(["power.SetMode(BestPowerEfficiency)", "indicator.SetPowerMode(BestPowerEfficiency)"], _log.Calls);
        Assert.Equal(PowerMode.BestPowerEfficiency, _controller.Current);
    }

    [Fact]
    public void Set_IndicatorDisabled_DoesNotTouchIndicator()
    {
        _indicatorEnabled = false;

        _controller.Set(PowerMode.BestPerformance);

        Assert.Equal(["power.SetMode(BestPerformance)"], _log.Calls);
    }

    [Fact]
    public void ToggleAndNotify_NotifiesAfterRefresh()
    {
        _controller.ToggleAndNotify();

        Assert.True(_backup.TryLoad(out PowerMode saved));
        Assert.Equal(PowerMode.Balanced, saved);
        Assert.Equal(
            [
                "power.Toggle",
                "indicator.SetPowerMode(BestPerformance)",
                "notify(電源モード: " + PowerModeNames.GetDisplayName(PowerMode.BestPerformance) + ")",
            ],
            _log.Calls);
    }

    [Fact]
    public void RestoreBackup_WithoutBackup_DoesNothing()
    {
        _controller.RestoreBackup();

        Assert.Empty(_log.Calls);
    }

    [Fact]
    public void RestoreBackup_SetsDeletesAndRefreshes()
    {
        _backup.Save(PowerMode.BestPerformance);

        _controller.RestoreBackup();

        Assert.False(File.Exists(_backup.FilePath));
        Assert.Equal(["power.SetMode(BestPerformance)", "indicator.SetPowerMode(BestPerformance)"], _log.Calls);
    }

    [Fact]
    public void RestoreOnStartup_SetsAndDeletesWithoutRefreshing()
    {
        _backup.Save(PowerMode.BestPerformance);

        _controller.RestoreOnStartup();

        Assert.False(File.Exists(_backup.FilePath));
        Assert.Equal(["power.SetMode(BestPerformance)"], _log.Calls);
    }
}
