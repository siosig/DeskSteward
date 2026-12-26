using System.Text.Json.Serialization;
using WindowsMetrics.Models.Features;

namespace WindowsMetrics.Models.DesktopPins;

public sealed class DesktopPinRule
{
    [JsonPropertyName("processName")]
    [JsonPropertyOrder(0)]
    public string ProcessName { get; set; } = string.Empty;

    [JsonPropertyName("isEnabled")]
    [JsonPropertyOrder(1)]
    public bool IsEnabled { get; set; } = true;

    public string NormalizedProcessName() => CppTrim.StripExeAndTrim(ProcessName);

    public DesktopPinRule Clone() => new() { ProcessName = ProcessName, IsEnabled = IsEnabled };
}

public enum DesktopPinRuleError
{
    None,
    EmptyName,
    DuplicateName,
    UnsupportedHost,
}

public static class DesktopPinRuleValidator
{
    public const string UwpHostProcessName = "ApplicationFrameHost";

    public static DesktopPinRuleError Validate(string processName, IEnumerable<string> otherProcessNames)
    {
        string name = CppTrim.StripExeAndTrim(processName);
        if (name.Length == 0)
        {
            return DesktopPinRuleError.EmptyName;
        }
        if (string.Equals(name, UwpHostProcessName, StringComparison.OrdinalIgnoreCase))
        {
            return DesktopPinRuleError.UnsupportedHost;
        }
        return otherProcessNames.Any(o => string.Equals(CppTrim.StripExeAndTrim(o), name, StringComparison.OrdinalIgnoreCase))
            ? DesktopPinRuleError.DuplicateName
            : DesktopPinRuleError.None;
    }
}
