using System.Drawing;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.StartupApps;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.StartupApps.Services;

public sealed class StartupAppServiceTests : IDisposable
{
    private const string A = @"C:\apps\a.exe";
    private const string B = @"C:\apps\b.exe";
    private const string C = @"C:\apps\c.exe";

    private readonly FakeStartupAppLauncher _launcher = new();
    private readonly ManualTimeProvider _time = new();
    private readonly FakeAppWindowPlacer _placer = new();
    private readonly StartupAppService _service;

    public StartupAppServiceTests()
    {
        _service = new StartupAppService(_launcher, _placer, new FakeStartupDisplayInfo(), _time);
    }

    public void Dispose() => _service.Dispose();

    private static StartupApp App(string path, bool enabled = true) => new() { ExePath = path, IsEnabled = enabled };

    private void Run() => _time.Advance(TimeSpan.Zero);

    [Fact]
    public void Start_LaunchesInOrder_OnlyOnTimerThread()
    {
        _service.Start([new StartupApp { ExePath = A, Arguments = "-x" }, App(B)]);
        Assert.Empty(_launcher.Launched);

        Run();

        Assert.Equal([(A, "-x"), (B, "")], _launcher.Launched);
        Assert.Equal(StartupAppState.Launched, _service.Status.GetState("a.exe"));
        Assert.Equal(StartupAppState.Launched, _service.Status.GetState("b.exe"));
    }

    [Fact]
    public void Start_SkipsRunningApp()
    {
        _launcher.Running.Add(A);
        _service.Start([App(A)]);
        Run();

        Assert.Empty(_launcher.Launched);
        Assert.Equal(StartupAppState.AlreadyRunning, _service.Status.GetState("a.exe"));
    }

    [Fact]
    public void Start_WithPlacement_Waits()
    {
        _launcher.Running.Add(A);
        StartupApp running = App(A);
        running.Placement = new WindowPlacement { Width = 100, Height = 100 };
        StartupApp launched = App(B);
        launched.Placement = running.Placement;

        _service.Start([running, launched]);
        Run();

        Assert.Equal(StartupAppState.Waiting, _service.Status.GetState("a.exe"));
        Assert.Equal(StartupAppState.Waiting, _service.Status.GetState("b.exe"));
    }

    [Fact]
    public void Start_UsesCopiesOfEnabledAppsOnly()
    {
        StartupApp a = App(A);
        _service.Start([a, App(B, enabled: false)]);
        a.ExePath = C;
        Run();

        Assert.Equal([(A, "")], _launcher.Launched);
        Assert.Equal(StartupAppState.NotRun, _service.Status.GetState("b.exe"));
    }

    [Theory]
    [InlineData(StartupLaunchResult.FileNotFound, StartupAppState.FileNotFound)]
    [InlineData(StartupLaunchResult.ElevationRequired, StartupAppState.ElevationRequired)]
    [InlineData(StartupLaunchResult.Failed, StartupAppState.LaunchFailed)]
    public void Start_FailureDoesNotAffectOthers(StartupLaunchResult result, StartupAppState expected)
    {
        _launcher.Results[A] = result;
        _launcher.Throwing.Add(B);

        _service.Start([App(A), App(B), App(C)]);
        Run();

        Assert.Equal(expected, _service.Status.GetState("a.exe"));
        Assert.Equal(StartupAppState.LaunchFailed, _service.Status.GetState("b.exe"));
        Assert.Equal(StartupAppState.Launched, _service.Status.GetState("c.exe"));
    }

    [Fact]
    public void StatusChanged_FiresOncePerChange()
    {
        int count = 0;
        _service.StatusChanged += () => count++;
        StartupAppStatusSnapshot before = _service.Status;

        _service.Start([App(A), App(B)]);
        Run();

        Assert.Equal(2, count);
        Assert.Equal(StartupAppState.NotRun, before.GetState("a.exe"));
    }

    [Fact]
    public void Start_DisposesTimerAfterAllItems()
    {
        _service.Start([App(A)]);
        Assert.Equal(1, _time.ActiveTimerCount);

        Run();

        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void Start_WithoutEnabledApps_CreatesNoTimer()
    {
        _service.Start([App(A, enabled: false)]);

        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void Start_SecondCallIsIgnored()
    {
        _service.Start([App(A)]);
        _service.Start([App(B)]);
        Run();
        _service.Start([App(C)]);
        Run();

        Assert.Equal([(A, "")], _launcher.Launched);
    }

    [Fact]
    public void Dispose_BeforeTimerFires_LaunchesNothing()
    {
        _service.Start([App(A)]);
        _service.Dispose();
        Run();

        Assert.Empty(_launcher.Launched);
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void Dispose_DuringLaunch_StopsRemainingItems()
    {
        _launcher.OnLaunch = _ => _service.Dispose();
        _service.Start([App(A), App(B)]);
        Run();

        Assert.Equal([(A, "")], _launcher.Launched);
    }

    private static readonly WindowPlacement Saved = new() { Desktop = 1, X = 10, Y = 20, Width = 300, Height = 200 };

    private static readonly WindowObservation Elsewhere = new(new Rectangle(500, 500, 300, 200), WindowShowState.Normal, 1, false);

    private static readonly WindowObservation InPlace = new(new Rectangle(10, 20, 300, 200), WindowShowState.Normal, 1, false);

    private static StartupApp Placed(string path) => new() { ExePath = path, Placement = Saved };

    private void Elapse(double seconds)
    {
        for (int i = 0; i < seconds * 2; i++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(500));
        }
    }

    private void StartPlaced()
    {
        _service.Start([Placed(A)]);
        Run();
    }

    private void Show(nint hwnd, WindowObservation observation, bool hasFrame = true, string exe = "a.exe")
    {
        _placer.Windows.Add(new AppWindow(hwnd, exe, hasFrame));
        _placer.Observations[hwnd] = observation;
    }

    private StartupAppState State() => _service.Status.GetState("a.exe");

    [Fact]
    public void Poll_AppliesToLateWindow_ThenFinishesWhenStable()
    {
        StartPlaced();
        Elapse(20);
        Assert.Empty(_placer.Applied);

        Show(1, Elsewhere);
        Elapse(0.5);
        Assert.Equal([((nint)1, Saved)], _placer.Applied);

        _placer.Observations[1] = InPlace;
        Elapse(6);

        Assert.Equal(StartupAppState.Placed, State());
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void Poll_PrefersFramedWindowOverEarlierFrameless()
    {
        StartPlaced();
        Show(1, Elsewhere, hasFrame: false);
        Elapse(0.5);
        Assert.Empty(_placer.Applied);
        Elapse(2);
        Assert.Equal(1, _placer.Applied[^1].Hwnd);

        Show(2, Elsewhere);
        Elapse(0.5);

        Assert.Equal(2, _placer.Applied[^1].Hwnd);
    }

    [Fact]
    public void Poll_GivesUpAfterTenReapplies()
    {
        StartPlaced();
        Show(1, Elsewhere);
        Elapse(30);

        Assert.Equal(10, _placer.Applied.Count);
        Assert.Equal(StartupAppState.NotKept, State());
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void Poll_AccessDenied()
    {
        _placer.ApplyResult = PlacementApplyResult.AccessDenied;
        StartPlaced();
        Show(1, Elsewhere);
        Elapse(0.5);

        Assert.Equal(StartupAppState.AccessDenied, State());
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void Poll_MissingDesktop_PlacesBoundsOnly()
    {
        _placer.DesktopCount = 0;
        StartPlaced();
        Show(1, InPlace with { Desktop = 0 });
        Elapse(10);
        Assert.Equal(StartupAppState.Waiting, State());

        Elapse(25);

        Assert.Equal(StartupAppState.PlacedWithoutDesktop, State());
    }

    [Fact]
    public void Poll_DesktopApiRecovers()
    {
        _placer.DesktopCount = 0;
        StartPlaced();
        Show(1, InPlace with { Desktop = 0 });
        Elapse(2);
        _placer.DesktopCount = 1;
        _placer.Observations[1] = InPlace;
        Elapse(6);

        Assert.Equal(StartupAppState.Placed, State());
    }

    [Fact]
    public void Poll_NoWindow_TimesOut()
    {
        StartPlaced();
        Elapse(181);

        Assert.Equal(StartupAppState.WindowNotFound, State());
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void Poll_OneFailingItemDoesNotAffectOthers()
    {
        _service.Start([Placed(A), Placed(B)]);
        Run();
        _placer.Windows.Add(new AppWindow(9, "a.exe", true));
        _placer.ThrowOnObserve.Add(9);
        Show(2, InPlace, exe: "b.exe");
        Elapse(6);

        Assert.Equal(StartupAppState.NotKept, State());
        Assert.Equal(StartupAppState.Placed, _service.Status.GetState("b.exe"));
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public async Task Capture_ReturnsPlacementOfWindow()
    {
        Show(1, InPlace);

        PlacementCapture capture = await _service.CaptureAsync(A);

        Assert.Equal(PlacementCaptureError.None, capture.Error);
        Assert.Equal(Saved, capture.Placement);
    }

    [Theory]
    [InlineData(false, PlacementCaptureError.NotRunning)]
    [InlineData(true, PlacementCaptureError.WindowNotFound)]
    public async Task Capture_WithoutWindow(bool running, PlacementCaptureError expected)
    {
        if (running)
        {
            _launcher.Running.Add(A);
        }

        PlacementCapture capture = await _service.CaptureAsync(A);

        Assert.Equal(expected, capture.Error);
        Assert.Null(capture.Placement);
    }

    [Fact]
    public async Task Capture_UnreadableWindow()
    {
        _placer.Windows.Add(new AppWindow(1, "a.exe", true));

        PlacementCapture capture = await _service.CaptureAsync(A);

        Assert.Equal(PlacementCaptureError.ReadFailed, capture.Error);
    }
}
