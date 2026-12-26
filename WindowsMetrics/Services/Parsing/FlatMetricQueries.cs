using WindowsMetrics.Models;

namespace WindowsMetrics.Services.Parsing;

internal static class FlatMetricQueries
{
    extension(IReadOnlyList<FlatMetric> metrics)
    {
        public bool HasMetric(string name) => metrics.Any(f => f.Name == name);

        public bool HasPrefix(string prefix) => metrics.Any(f => f.Name.StartsWith(prefix, StringComparison.Ordinal));

        public bool HasLabel(string labelKey) => metrics.Any(f => f.Labels.ContainsKey(labelKey));

        public double GaugeOrZero(string name) => metrics.FirstOrDefault(f => f.Name == name)?.Value ?? 0;

        public double? PositiveGauge(string name, string? labelKey = null, string? labelValue = null)
        {
            var match = metrics.FirstOrDefault(f => f.Name == name &&
                (labelKey == null || (f.Labels.TryGetValue(labelKey, out var v) && v == labelValue)));
            return match?.Value is double d && d > 0 ? d : null;
        }
    }
}
