using System.Text.Json.Serialization;
using WindowsMetrics.Models.Features;

namespace WindowsMetrics.Models.Priority;

// The numeric order must not change: saved settings and comparisons depend on it.
public enum PriorityLevel
{
    Idle = 0,
    BelowNormal = 1,
    Normal = 2,
    AboveNormal = 3,
    High = 4,
    Realtime = 5
}

public sealed class ProcessPriorityRule
{
    [JsonPropertyName("processName")]
    [JsonPropertyOrder(0)]
    public string ProcessName { get; set; } = string.Empty;

    [JsonPropertyName("targetPriority")]
    [JsonPropertyOrder(1)]
    public PriorityLevel TargetPriority { get; set; } = PriorityLevel.Normal;

    [JsonPropertyName("maxBackoffExponent")]
    [JsonPropertyOrder(2)]
    public int MaxBackoffExponent { get; set; } = 6;

    [JsonPropertyName("isEnabled")]
    [JsonPropertyOrder(3)]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("useECoreOnly")]
    [JsonPropertyOrder(4)]
    public bool UseECoreOnly { get; set; } = false;

    public string NormalizedProcessName() => CppTrim.StripExeAndTrim(ProcessName);

    public bool IsValid() => CppTrim.Trim(ProcessName).Length > 0;

    public int ValidatedMaxBackoffExponent() => Math.Clamp(MaxBackoffExponent, 0, 10);

    public ProcessPriorityRule Clone() => new()
    {
        ProcessName = ProcessName,
        TargetPriority = TargetPriority,
        MaxBackoffExponent = MaxBackoffExponent,
        IsEnabled = IsEnabled,
        UseECoreOnly = UseECoreOnly,
    };
}
