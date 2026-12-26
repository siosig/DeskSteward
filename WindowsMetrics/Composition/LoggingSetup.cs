using System.Globalization;
using System.IO;
using Serilog;
using Serilog.Events;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Composition;

internal static class LoggingSetup
{
    public static Serilog.ILogger CreateLogger()
    {
        var logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WindowsMetrics", "logs");

        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .MinimumLevel.Override(FeatureLog.SourcePrefix, FeatureLog.LevelSwitch)
            .WriteTo.File(
                Path.Combine(logDirectory, "windowsmetrics-.log"),
                formatProvider: CultureInfo.CurrentCulture,
                rollingInterval: RollingInterval.Day,
                fileSizeLimitBytes: 1_048_576,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: 5)
            .CreateLogger();
    }
}
