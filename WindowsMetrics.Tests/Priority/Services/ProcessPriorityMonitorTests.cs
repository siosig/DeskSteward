using System.Diagnostics;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Services.Abstractions.Priority;
using WindowsMetrics.Services.Priority;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Priority.Services;

public sealed class ProcessPriorityMonitorTests
{
    private readonly FakeProcessPriorityService _service = new();

    private ProcessPriorityMonitor MakeMonitor(TimeProvider? time = null) =>
        new(_service, new FakeECoreCpuInfo(), time ?? TimeProvider.System);

    private static ProcessPriorityRule MakeRule(string name, PriorityLevel priority) => new()
    {
        ProcessName = name,
        TargetPriority = priority,
        MaxBackoffExponent = 6,
        IsEnabled = true,
        UseECoreOnly = false,
    };

    private MonitorResult? Evaluate(ProcessPriorityRule rule)
    {
        using ProcessPriorityMonitor monitor = MakeMonitor();
        var state = new RuleRuntimeState(rule, 1, TimeSpan.Zero);
        monitor.EvaluateRule(rule, state);
        return state.LastResult;
    }

    [Fact]
    public void EvaluateRule_SkippedWhenNoProcess() =>
        Assert.Equal(MonitorResult.Skipped, Evaluate(MakeRule("chrome", PriorityLevel.BelowNormal)));

    [Fact]
    public void EvaluateRule_ChangesPriority()
    {
        _service.MockProcesses["chrome"] = [new ProcessPriorityEntry(1234, ProcessPriorityClass.Normal)];

        Assert.Equal(MonitorResult.Success, Evaluate(MakeRule("chrome", PriorityLevel.BelowNormal)));
        Assert.True(_service.SetCalls >= 1);
    }

    [Fact]
    public void EvaluateRule_SkippedWhenAlreadyTarget()
    {
        _service.MockProcesses["chrome"] = [new ProcessPriorityEntry(1234, ProcessPriorityClass.BelowNormal)];

        Assert.Equal(MonitorResult.Skipped, Evaluate(MakeRule("chrome", PriorityLevel.BelowNormal)));
    }

    [Fact]
    public void EvaluateRule_SchedulesNextCheckFromInjectedTime()
    {
        var time = new ManualTimeProvider();
        time.Advance(TimeSpan.FromSeconds(100));
        using ProcessPriorityMonitor monitor = MakeMonitor(time);
        ProcessPriorityRule rule = MakeRule("chrome", PriorityLevel.BelowNormal);
        var state = new RuleRuntimeState(rule, 10, TimeSpan.Zero);

        monitor.EvaluateRule(rule, state);

        Assert.Equal(TimeSpan.FromSeconds(110), state.NextCheckTime);
    }

    [Fact]
    public void EvaluateRule_FailedWhenSetFails()
    {
        _service.MockProcesses["chrome"] = [new ProcessPriorityEntry(1234, ProcessPriorityClass.Normal)];
        _service.FailSetPriority = true;

        Assert.Equal(MonitorResult.Failed, Evaluate(MakeRule("chrome", PriorityLevel.BelowNormal)));
    }

    [Fact]
    public void UpdateRules_SyncsRuntimeStates()
    {
        using ProcessPriorityMonitor monitor = MakeMonitor();
        List<ProcessPriorityRule> rules =
        [
            MakeRule("chrome", PriorityLevel.BelowNormal),
            MakeRule("opera", PriorityLevel.Normal),
        ];

        monitor.UpdateRules(rules);
        Assert.Equal(2, monitor.RuntimeStatesCount);

        rules.RemoveAt(rules.Count - 1);
        monitor.UpdateRules(rules);
        Assert.Equal(1, monitor.RuntimeStatesCount);

        monitor.Stop();
    }

    [Fact]
    public void EvaluateRule_DisabledRule_IsSkipped()
    {
        _service.MockProcesses["chrome"] = [new ProcessPriorityEntry(1234, ProcessPriorityClass.Normal)];
        ProcessPriorityRule rule = MakeRule("chrome", PriorityLevel.BelowNormal);
        rule.IsEnabled = false;

        Assert.Equal(MonitorResult.Skipped, Evaluate(rule));
        Assert.Equal(0, _service.GetCalls);
    }

    [Fact]
    public void StartAndStop_DoesNotThrow()
    {
        using ProcessPriorityMonitor monitor = MakeMonitor();
        List<ProcessPriorityRule> rules = [MakeRule("chrome", PriorityLevel.BelowNormal)];

        monitor.Start(rules, 1);
        Assert.Equal(1, monitor.RuntimeStatesCount);
        monitor.Stop();
    }
}
