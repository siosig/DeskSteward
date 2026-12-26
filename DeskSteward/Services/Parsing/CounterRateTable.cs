using DeskSteward.Models;

namespace DeskSteward.Services.Parsing;

/// <summary>Holds the tracking for each cumulative counter and the latest valid rate.</summary>
internal sealed class CounterRateTable
{
    private readonly Dictionary<string, CounterTracker> _counters = [];
    private readonly Dictionary<string, double> _lastValidRate = [];

    // Returns null if the rate cannot be computed.
    public double? Update(string key, FlatMetric sample)
    {
        if (!_counters.TryGetValue(key, out var tracker))
        {
            tracker = new CounterTracker();
            _counters[key] = tracker;
        }

        return tracker.UpdateAndGetRate(sample.Value, sample.TimeNano);
    }

    // Uses the first match of the cumulative value. If the rate cannot be computed, returns the last valid value, or null if there is none.
    public double? RateOrLast(IReadOnlyList<FlatMetric> metrics, string name, string labelKey, string labelValue)
    {
        var match = metrics.FirstOrDefault(f => f.Name == name && f.IsCumulative &&
            f.Labels.TryGetValue(labelKey, out var v) && v == labelValue);
        if (match is null) return null;

        var key = $"{name}|{labelKey}={labelValue}";
        var rate = Update(key, match);
        if (rate.HasValue)
        {
            _lastValidRate[key] = rate.Value;
            return rate;
        }

        return _lastValidRate.TryGetValue(key, out var cached) ? cached : null;
    }
}
