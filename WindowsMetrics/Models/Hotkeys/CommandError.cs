namespace WindowsMetrics.Models.Hotkeys;

/// <summary>
/// Internal command execution error. Each command category class returns this type directly to avoid an intermediate conversion layer.
/// </summary>
public enum CommandError
{
    /// <summary>The command ID is out of range, or has no execution path (accepted as an argument for backward compatibility but not processed).</summary>
    InvalidCommand,

    /// <summary>Attempted to execute a command on an unsupported Windows version or environment.</summary>
    PlatformNotSupported,

    /// <summary>Administrator privileges are required.</summary>
    AccessDenied,

    /// <summary>Failed to launch the process.</summary>
    ProcessLaunchFailed,

    /// <summary>A Win32 API call failed.</summary>
    ApiCallFailed,
}
