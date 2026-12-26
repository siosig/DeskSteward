using WindowsMetrics.Models.Features;
using WindowsMetrics.Services.Abstractions.Features;

namespace WindowsMetrics.Tests.Support.Features;

/// <summary>Runs posted work immediately on the calling thread.</summary>
internal sealed class InlineDispatcher : IFeatureDispatcher
{
    public void Post(Action action) => action();

    public Task InvokeAsync(Action action)
    {
        action();
        return Task.CompletedTask;
    }

    public Task<T> InvokeAsync<T>(Func<T> func) => Task.FromResult(func());
}

internal sealed class FakeFeatureSettingsStore : IFeatureSettingsStore
{
    public FeatureSettings Stored { get; set; } = new();

    public bool SaveSucceeds { get; set; } = true;

    public int SaveCount { get; private set; }

    public FeatureSettings Load() => Stored.Clone();

    public bool Save(FeatureSettings settings)
    {
        SaveCount++;
        if (SaveSucceeds)
        {
            Stored = settings.Clone();
        }
        return SaveSucceeds;
    }
}

internal sealed class FakeKurokoGuard : IKurokoGuard
{
    public bool KurokoRunning { get; set; }

    public int HoldCalls { get; private set; }

    public int ReleaseCalls { get; private set; }

    public bool TryHold()
    {
        HoldCalls++;
        return !KurokoRunning;
    }

    public void Release() => ReleaseCalls++;
}
