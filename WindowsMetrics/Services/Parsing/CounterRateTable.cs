using WindowsMetrics.Models;

namespace WindowsMetrics.Services.Parsing;

/// <summary>累積カウンターごとの追跡と、直近の有効な率を保持する。</summary>
internal sealed class CounterRateTable
{
    private readonly Dictionary<string, CounterTracker> _counters = [];
    private readonly Dictionary<string, double> _lastValidRate = [];

    // 率を計算できなければ null を返す。
    public double? Update(string key, FlatMetric sample)
    {
        if (!_counters.TryGetValue(key, out var tracker))
        {
            tracker = new CounterTracker();
            _counters[key] = tracker;
        }

        return tracker.UpdateAndGetRate(sample.Value, sample.TimeNano);
    }

    // 累積値の最初の一致を使う。率を計算できなければ最後の有効値、それも無ければ null を返す。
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
