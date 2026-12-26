using Serilog;
using Serilog.Core;
using Serilog.Events;
using System.IO;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Services.Abstractions.DesktopPins;
using WindowsMetrics.Services.DesktopPins;

namespace WindowsMetrics.Tests.DesktopPins.Services;

[Collection("OsState")]
public sealed class DesktopPinEngineTests : IDisposable
{
    private const int Disconnected = DesktopPinHResults.RpcServerUnavailable;
    private const int AccessDenied = unchecked((int)0x80070005);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "WindowsMetricsTests", Guid.NewGuid().ToString("N"));
    private readonly FakeDesktopPinShell _shell = new();
    private readonly DesktopPinRecordStore _store;
    private readonly DesktopPinEngine _engine;

    public DesktopPinEngineTests()
    {
        _store = new DesktopPinRecordStore(_directory);
        _engine = new DesktopPinEngine(_shell, _store);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static DesktopPinRuleSet Rules(params string[] names) =>
        DesktopPinRuleSet.Create(names.Select(n => new DesktopPinRule { ProcessName = n }));

    private DesktopPinOutcome Evaluate(string process, bool isFinal = false, params string[] rules) =>
        _engine.EvaluateForeground(Rules(rules.Length == 0 ? [process] : rules), 1, process, isFinal);

    private DesktopPinRuleState StateOf(string name) => _engine.Status.GetRuleStatus(name).State;

    [Fact]
    public void Evaluate_UnlistedProcess_DoesNotCallShell()
    {
        Assert.Equal(DesktopPinOutcome.Completed, Evaluate("other", false, "a"));
        Assert.Empty(_shell.Calls);
    }

    [Fact]
    public void Evaluate_NotPinned_PinsAndRecords()
    {
        Assert.Equal(DesktopPinOutcome.Completed, Evaluate("a.exe", false, "a"));

        Assert.Equal(1, _shell.Count("PinAppId"));
        Assert.Equal(new DesktopPinRecord("a", "App.Id"), Assert.Single(_store.Records));
        Assert.True(File.Exists(_store.FilePath));
        Assert.Equal(DesktopPinRuleState.Applied, StateOf("A"));
        Assert.Equal(DesktopPinAvailability.Available, _engine.Status.Availability);
    }

    [Fact]
    public void Evaluate_PinnedByUser_IsNotRecorded()
    {
        _shell.Pinned.Add("App.Id");

        Evaluate("a");

        Assert.Equal(0, _shell.Count("PinAppId"));
        Assert.Empty(_store.Records);
        Assert.Equal(DesktopPinRuleState.Applied, StateOf("a"));
    }

    [Fact]
    public void Evaluate_SharedAppId_RecordsSecondProcess()
    {
        Evaluate("a", false, "a", "b");
        Evaluate("b", false, "a", "b");

        Assert.Equal(1, _shell.Count("PinAppId"));
        Assert.Equal(["a", "b"], _store.Records.Select(r => r.ProcessName));
    }

    [Fact]
    public void Evaluate_Disconnected_ReconnectsOnce()
    {
        _shell.IsPinnedResults.Enqueue(Disconnected);

        Assert.Equal(DesktopPinOutcome.Completed, Evaluate("a"));
        Assert.Equal(2, _shell.Count("Connect"));
        Assert.Equal(1, _shell.Count("Disconnect"));
        Assert.Equal(DesktopPinRuleState.Applied, StateOf("a"));
    }

    [Fact]
    public void Evaluate_DisconnectedTwice_ReportsDisconnected()
    {
        _shell.IsPinnedResults.Enqueue(Disconnected);
        _shell.IsPinnedResults.Enqueue(Disconnected);

        Assert.Equal(DesktopPinOutcome.RetryLater, Evaluate("a"));
        Assert.Equal(DesktopPinAvailability.Disconnected, _engine.Status.Availability);
        Assert.Equal(DesktopPinRuleState.NotApplied, StateOf("a"));
    }

    [Theory]
    [InlineData(false, DesktopPinOutcome.RetryLater, DesktopPinRuleState.NotApplied)]
    [InlineData(true, DesktopPinOutcome.Completed, DesktopPinRuleState.Failed)]
    public void Evaluate_OtherFailure_FailsOnlyOnFinalAttempt(bool isFinal, DesktopPinOutcome outcome, DesktopPinRuleState state)
    {
        _shell.PinResults.Enqueue(AccessDenied);

        Assert.Equal(outcome, Evaluate("a", isFinal));
        Assert.Equal(state, StateOf("a"));
        Assert.Empty(_store.Records);
    }

    [Fact]
    public void Evaluate_NoViewOnFinalAttempt_KeepsState()
    {
        _shell.AppIdResults.Enqueue(DesktopPinHResults.ElementNotFound);

        Assert.Equal(DesktopPinOutcome.RetryLater, Evaluate("a", isFinal: true));
        Assert.Equal(DesktopPinRuleState.NotApplied, StateOf("a"));
    }

    [Fact]
    public void Evaluate_EmptyAppId_Fails()
    {
        _shell.AppId = string.Empty;

        Evaluate("a", isFinal: true);

        Assert.Equal(new DesktopPinRuleStatus(DesktopPinRuleState.Failed, DesktopPinHResults.Unexpected), _engine.Status.GetRuleStatus("a"));
    }

    [Fact]
    public void Evaluate_FailureDoesNotAffectOtherRules()
    {
        _shell.PinResults.Enqueue(AccessDenied);
        Evaluate("a", true, "a", "b");
        Evaluate("b", false, "a", "b");

        Assert.Equal(DesktopPinRuleState.Failed, StateOf("a"));
        Assert.Equal(DesktopPinRuleState.Applied, StateOf("b"));
    }

    [Theory]
    [InlineData(DesktopPinConnectStage.Activate, DesktopPinHResults.NoInterface, DesktopPinAvailability.Disconnected)]
    [InlineData(DesktopPinConnectStage.QueryService, Disconnected, DesktopPinAvailability.Disconnected)]
    [InlineData(DesktopPinConnectStage.QueryService, DesktopPinHResults.NoInterface, DesktopPinAvailability.Unsupported)]
    public void Probe_ConnectFailureIsClassifiedAndRecovers(DesktopPinConnectStage stage, int hr, DesktopPinAvailability expected)
    {
        _shell.ConnectResults.Enqueue((hr, stage));

        _engine.Probe();
        Assert.Equal(expected, _engine.Status.Availability);
        Assert.Equal(hr, _engine.Status.AvailabilityHResult);

        _engine.Probe();
        Assert.Equal(DesktopPinAvailability.Available, _engine.Status.Availability);
    }

    [Fact]
    public void Evaluate_UnsupportedCall_StaysUnsupportedUntilACallSucceeds()
    {
        _shell.IsPinnedResults.Enqueue(DesktopPinHResults.NotImplemented);
        _shell.IsPinnedResults.Enqueue(DesktopPinHResults.NotImplemented);

        Evaluate("a");
        DesktopPinStatusSnapshot first = _engine.Status;
        Evaluate("a");
        _engine.Probe();

        Assert.Same(first, _engine.Status);
        Assert.Equal(DesktopPinAvailability.Unsupported, first.Availability);

        Evaluate("a");
        Assert.Equal(DesktopPinAvailability.Available, _engine.Status.Availability);
    }

    [Fact]
    public void Status_ReferenceIsKeptWhenUnchanged()
    {
        Evaluate("a");
        DesktopPinStatusSnapshot first = _engine.Status;

        Evaluate("a");

        Assert.Same(first, _engine.Status);
    }

    [Fact]
    public void Release_UnpinsRecordedApp()
    {
        Evaluate("a");

        Assert.False(_engine.ReleaseOrphans(DesktopPinRuleSet.Empty));

        Assert.Equal(1, _shell.Count("UnpinAppId"));
        Assert.Empty(_store.Records);
        Assert.Equal(DesktopPinRuleState.NotApplied, StateOf("a"));
    }

    [Fact]
    public void Release_AlreadyUnpinned_OnlyRemovesRecord()
    {
        Evaluate("a");
        _shell.Pinned.Clear();

        Assert.False(_engine.ReleaseOrphans(DesktopPinRuleSet.Empty));

        Assert.Equal(0, _shell.Count("UnpinAppId"));
        Assert.Empty(_store.Records);
    }

    [Fact]
    public void Release_SharedAppId_KeepsPin()
    {
        Evaluate("a", false, "a", "b");
        Evaluate("b", false, "a", "b");
        _shell.Calls.Clear();

        Assert.False(_engine.ReleaseOrphans(Rules("b")));

        Assert.Empty(_shell.Calls);
        Assert.Equal("b", Assert.Single(_store.Records).ProcessName);
    }

    [Fact]
    public void Release_Failure_KeepsRecordAndReturnsTrue()
    {
        Evaluate("a");
        _shell.UnpinResults.Enqueue(AccessDenied);

        Assert.True(_engine.ReleaseOrphans(DesktopPinRuleSet.Empty));
        Assert.Single(_store.Records);

        Assert.False(_engine.ReleaseOrphans(DesktopPinRuleSet.Empty));
        Assert.Empty(_store.Records);
    }

    [Fact]
    public void Release_Disconnected_ReconnectsOnce()
    {
        Evaluate("a");
        _shell.UnpinResults.Enqueue(Disconnected);
        _shell.Calls.Clear();

        Assert.False(_engine.ReleaseOrphans(DesktopPinRuleSet.Empty));

        Assert.Equal(2, _shell.Count("Connect"));
        Assert.Equal(2, _shell.Count("UnpinAppId"));
    }

    private void EvaluateWithoutAppId(nint hwnd, params string[] rules)
    {
        _shell.AppIdResults.Enqueue(DesktopPinHResults.AppIdNotFound);
        _engine.EvaluateForeground(Rules(rules), hwnd, rules[0], false);
    }

    [Fact]
    public void Evaluate_NoAppId_PinsWindowAndRecords()
    {
        EvaluateWithoutAppId(1, "a");

        Assert.Equal(0, _shell.Count("PinAppId"));
        Assert.Equal([(nint)1], _shell.PinnedWindows);
        Assert.Equal(new DesktopPinRecord("a", "", 1), Assert.Single(_store.Records));
        Assert.Equal(DesktopPinRuleState.Applied, StateOf("a"));
    }

    [Fact]
    public void Evaluate_NoAppId_WindowPinnedByUser_IsNotRecorded()
    {
        _shell.PinnedWindows.Add(1);

        EvaluateWithoutAppId(1, "a");

        Assert.Equal(0, _shell.Count("PinWindow"));
        Assert.Empty(_store.Records);
        Assert.Equal(DesktopPinRuleState.Applied, StateOf("a"));
    }

    [Fact]
    public void Evaluate_NoAppId_DropsRecordsOfClosedWindows()
    {
        EvaluateWithoutAppId(1, "a");
        _shell.ClosedWindows.Add(1);

        EvaluateWithoutAppId(2, "a");

        Assert.Equal(2, Assert.Single(_store.Records).Window);
    }

    [Fact]
    public void Release_WindowRecord_UnpinsWindow()
    {
        EvaluateWithoutAppId(1, "a");

        Assert.False(_engine.ReleaseOrphans(DesktopPinRuleSet.Empty));

        Assert.Empty(_shell.PinnedWindows);
        Assert.Empty(_store.Records);
    }

    [Fact]
    public void Release_ClosedWindow_OnlyRemovesRecord()
    {
        EvaluateWithoutAppId(1, "a");
        _shell.ClosedWindows.Add(1);

        Assert.False(_engine.ReleaseOrphans(DesktopPinRuleSet.Empty));

        Assert.Equal(0, _shell.Count("UnpinWindow"));
        Assert.Empty(_store.Records);
    }

    [Fact]
    public void Release_WindowRecord_IsNotSharedWithAnotherProcess()
    {
        EvaluateWithoutAppId(1, "a", "b");
        EvaluateWithoutAppId(2, "b", "a");

        _engine.ReleaseOrphans(Rules("b"));

        Assert.Equal([(nint)2], _shell.PinnedWindows);
        Assert.Equal("b", Assert.Single(_store.Records).ProcessName);
    }

    [Fact]
    public void ApplyToWindows_AppliesOnlyListedProcesses()
    {
        _engine.ApplyToWindows(Rules("a"), [(1, "other.exe"), (2, "a.exe")]);

        Assert.Equal(1, _shell.Count("GetAppUserModelId"));
        Assert.Equal(DesktopPinRuleState.Applied, StateOf("a"));
    }

    [Fact]
    public void SameFailure_IsLoggedOnce()
    {
        CollectingSink sink = new();
        ILogger previous = Log.Logger;
        Log.Logger = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        try
        {
            for (int i = 0; i < 3; i++)
            {
                _shell.PinResults.Enqueue(AccessDenied);
                Evaluate("a", isFinal: true);
            }
            Assert.Equal(1, sink.Count(LogEventLevel.Warning));

            Evaluate("a");
            _shell.Pinned.Clear();
            _shell.PinResults.Enqueue(AccessDenied);
            Evaluate("a", isFinal: true);
            Assert.Equal(2, sink.Count(LogEventLevel.Warning));
        }
        finally
        {
            Log.Logger = previous;
        }
    }

    private sealed class CollectingSink : ILogEventSink
    {
        private readonly List<LogEvent> _events = [];

        public void Emit(LogEvent logEvent) => _events.Add(logEvent);

        public int Count(LogEventLevel level) => _events.Count(e => e.Level == level);
    }
}
