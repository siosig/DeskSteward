using System.IO;
using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.StartupApps;

public sealed class StartupApp
{
    [JsonPropertyName("exePath")]
    [JsonPropertyOrder(0)]
    public string ExePath { get; set; } = string.Empty;

    [JsonPropertyName("arguments")]
    [JsonPropertyOrder(1)]
    public string Arguments { get; set; } = string.Empty;

    [JsonPropertyName("isEnabled")]
    [JsonPropertyOrder(2)]
    public bool IsEnabled { get; set; } = true;

    [JsonPropertyName("placement")]
    [JsonPropertyOrder(3)]
    public WindowPlacement? Placement { get; set; }

    public string ExeFileName() => Path.GetFileName(ExePath);

    // WindowPlacement is immutable, so the reference is shared.
    public StartupApp Clone() => new() { ExePath = ExePath, Arguments = Arguments, IsEnabled = IsEnabled, Placement = Placement };
}

public enum StartupAppError
{
    None,
    EmptyPath,
    NotAbsoluteExe,
    DuplicateName,
}

public static class StartupAppValidator
{
    public static string NormalizePath(string input)
    {
        string path = input.Trim();
        if (path.Length >= 2 && path[0] == '"' && path[^1] == '"')
        {
            path = path[1..^1].Trim();
        }
        return path;
    }

    public static StartupAppError Validate(string exePath, IEnumerable<string> otherExePaths)
    {
        string path = NormalizePath(exePath);
        if (path.Length == 0)
        {
            return StartupAppError.EmptyPath;
        }
        if (!Path.IsPathFullyQualified(path) || !string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
        {
            return StartupAppError.NotAbsoluteExe;
        }
        string name = Path.GetFileName(path);
        return otherExePaths.Any(o => string.Equals(Path.GetFileName(NormalizePath(o)), name, StringComparison.OrdinalIgnoreCase))
            ? StartupAppError.DuplicateName
            : StartupAppError.None;
    }
}
