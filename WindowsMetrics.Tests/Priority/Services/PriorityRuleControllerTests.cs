using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Services.Priority;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Priority.Services;

public sealed class PriorityRuleControllerTests : IDisposable
{
    private readonly FeatureSettings _settings = new();
    private readonly FakeProcessPriorityService _service = new();
    private readonly ProcessPriorityMonitor _monitor;
    private readonly PriorityRuleController _controller;
    private int _saveCount;

    public PriorityRuleControllerTests()
    {
        _settings.ProcessPriorityRules =
        [
            new ProcessPriorityRule { ProcessName = "Foo.exe", IsEnabled = true },
            new ProcessPriorityRule { ProcessName = "foo", IsEnabled = true },
            new ProcessPriorityRule { ProcessName = "bar.exe", IsEnabled = true },
        ];
        _monitor = new ProcessPriorityMonitor(_service, new FakeECoreCpuInfo(), new ManualTimeProvider());
        _controller = new PriorityRuleController(() => _settings, () => _saveCount++, _monitor, _service);
    }

    public void Dispose() => _monitor.Dispose();

    [Fact]
    public void SetRuleEnabled_UpdatesEveryNameMatchIgnoringCaseAndSaves()
    {
        _controller.SetRuleEnabled("FOO", false);

        Assert.Equal([false, false, true], _settings.ProcessPriorityRules.Select(r => r.IsEnabled));
        Assert.Equal(1, _saveCount);
    }

    [Fact]
    public void SetRuleEnabled_WithoutMatch_DoesNotSave()
    {
        _controller.SetRuleEnabled("baz", false);

        Assert.Equal(0, _saveCount);
    }

    [Fact]
    public void PauseAll_DisablesEveryRuleAndSaves()
    {
        _controller.PauseAll();

        Assert.All(_settings.ProcessPriorityRules, rule => Assert.False(rule.IsEnabled));
        Assert.Equal(1, _saveCount);
    }

    [Fact]
    public void ProbeAccessibility_BlocksOnlyValidInaccessibleRules()
    {
        _service.Inaccessible.Add("bar");

        IReadOnlyList<bool> blocked = _controller.ProbeAccessibility(
        [
            new ProcessPriorityRule { ProcessName = "bar.exe" },
            new ProcessPriorityRule { ProcessName = "foo.exe" },
            new ProcessPriorityRule { ProcessName = "  " },
        ]);

        Assert.Equal([true, false, false], blocked);
    }
}
