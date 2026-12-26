using Serilog;
using Serilog.Core;
using Serilog.Events;
using WindowsMetrics.Models.Features;

namespace WindowsMetrics.Services.Diagnostics;

/// <summary>Category loggers of the integrated features, filtered by their own runtime level switch.</summary>
public static class FeatureLog
{
    public const string SourcePrefix = "WindowsMetrics.Features";

    public static LoggingLevelSwitch LevelSwitch { get; } = new(LogEventLevel.Warning);

    public static ILogger App => For("app");
    public static ILogger Ime => For("ime");
    public static ILogger Pixel => For("pixel");
    public static ILogger Priority => For("priority");
    public static ILogger Power => For("power");
    public static ILogger Display => For("display");
    public static ILogger Settings => For("settings");
    public static ILogger Hotkey => For("hotkey");
    public static ILogger Hook => For("hook");
    public static ILogger Command => For("command");
    public static ILogger DesktopPin => For("desktoppin");
    public static ILogger StartupApp => For("startupapp");

    public static void SetLevel(LogLevel level) => LevelSwitch.MinimumLevel = ToSerilogLevel(level);

    public static LogEventLevel ToSerilogLevel(LogLevel level) => level switch
    {
        LogLevel.Trace => LogEventLevel.Verbose,
        LogLevel.Debug => LogEventLevel.Debug,
        LogLevel.Info => LogEventLevel.Information,
        LogLevel.Warn => LogEventLevel.Warning,
        LogLevel.Error => LogEventLevel.Error,
        LogLevel.Critical => LogEventLevel.Fatal,
        _ => LogEventLevel.Warning,
    };

    // Resolved on every call so that a logger configured after the first use is picked up.
    private static ILogger For(string category) =>
        Serilog.Log.Logger.ForContext(Constants.SourceContextPropertyName, $"{SourcePrefix}.{category}");
}
