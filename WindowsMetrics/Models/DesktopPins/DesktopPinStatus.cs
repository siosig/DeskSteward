namespace WindowsMetrics.Models.DesktopPins;

public enum DesktopPinRuleState
{
    NotApplied,
    Applied,
    Failed,
}

public readonly record struct DesktopPinRuleStatus(DesktopPinRuleState State, int HResult);

public enum DesktopPinAvailability
{
    Unknown,
    Available,
    Disconnected,
    Unsupported,
}

// Immutable: the worker replaces it and the UI thread reads it.
public sealed class DesktopPinStatusSnapshot(
    DesktopPinAvailability availability,
    int availabilityHResult,
    IReadOnlyDictionary<string, DesktopPinRuleStatus> ruleStatuses)
{
    private readonly Dictionary<string, DesktopPinRuleStatus> _ruleStatuses = new(ruleStatuses, StringComparer.OrdinalIgnoreCase);

    public static DesktopPinStatusSnapshot Initial { get; } =
        new(DesktopPinAvailability.Unknown, 0, new Dictionary<string, DesktopPinRuleStatus>());

    public DesktopPinAvailability Availability { get; } = availability;

    public int AvailabilityHResult { get; } = availabilityHResult;

    public DesktopPinRuleStatus GetRuleStatus(string processName) =>
        _ruleStatuses.TryGetValue(processName, out DesktopPinRuleStatus status)
            ? status
            : new DesktopPinRuleStatus(DesktopPinRuleState.NotApplied, 0);
}
