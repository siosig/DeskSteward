using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Services.Features;
using WindowsMetrics.Services.Ime;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Features;

public sealed class FeatureHostImeTests : IDisposable
{
    private readonly FeatureHostHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task EverythingOff_NothingIsStartedOrTouched()
    {
        await _harness.Host.StartAsync();

        Assert.Equal(0, _harness.Keyboard.LeaseCount);
        Assert.False(_harness.Mouse.IsRunning);
        Assert.Empty(_harness.Log.Calls);
    }

    [Fact]
    public async Task Indicator_Enabled_StartsMonitoringAndTracking()
    {
        _harness.Store.Stored.MouseCursorIndicator.IsVisible = true;

        await _harness.Host.StartAsync();

        Assert.Equal(1, _harness.Keyboard.LeaseCount);
        Assert.True(_harness.Mouse.IsRunning);
        Assert.Contains("indicator.ApplySettings", _harness.Log.Calls);
        Assert.DoesNotContain("background.ApplySettings", _harness.Log.Calls);
    }

    [Fact]
    public async Task BackgroundOnly_DoesNotTrackTheCursor()
    {
        _harness.Store.Stored.BackgroundImage.IsVisible = true;

        await _harness.Host.StartAsync();

        Assert.False(_harness.Mouse.IsRunning);
        Assert.Contains("background.ApplySettings", _harness.Log.Calls);
    }

    [Fact]
    public async Task Toggle_Off_ReleasesTheHookAndSaves()
    {
        _harness.Store.Stored.MouseCursorIndicator.IsVisible = true;
        await _harness.Host.StartAsync();

        _harness.Host.ToggleIndicator();

        Assert.False(_harness.Store.Stored.MouseCursorIndicator.IsVisible);
        Assert.Equal(0, _harness.Keyboard.LeaseCount);
        Assert.False(_harness.Mouse.IsRunning);
    }

    [Fact]
    public async Task KurokoRunning_NothingRuns()
    {
        _harness.Store.Stored.MouseCursorIndicator.IsVisible = true;
        _harness.Guard.KurokoRunning = true;

        await _harness.Host.StartAsync();

        Assert.Equal(0, _harness.Keyboard.LeaseCount);
        Assert.Empty(_harness.Log.Calls);
    }

    [Fact]
    public async Task DraggedPosition_IsSaved()
    {
        _harness.Store.Stored.BackgroundImage.IsVisible = true;
        await _harness.Host.StartAsync();
        var position = new BackgroundImagePosition("m", BackgroundImageAnchor.TopLeft, 3, 4);

        _harness.Background.Commit(position);

        Assert.Equal(position, _harness.Store.Stored.BackgroundImage.Position);
    }

    [Fact]
    public async Task TogglePixelDetection_SwitchesBetweenZeroAndDefault()
    {
        await _harness.Host.StartAsync();

        _harness.Host.TogglePixelDetection();
        Assert.Equal(0, _harness.Store.Stored.PixelVerificationIntervalMs);

        _harness.Host.TogglePixelDetection();
        Assert.Equal(2000, _harness.Store.Stored.PixelVerificationIntervalMs);
    }

    [Fact]
    public async Task Stop_ReleasesTheHook()
    {
        _harness.Store.Stored.MouseCursorIndicator.IsVisible = true;
        await _harness.Host.StartAsync();

        await _harness.Host.StopAsync();

        Assert.Equal(0, _harness.Keyboard.LeaseCount);
    }
}
