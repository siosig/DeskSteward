using System.Globalization;
using System.IO;
using Serilog;
using Serilog.Events;
using DeskSteward.Services.Diagnostics;

namespace DeskSteward.Composition;

internal static class LoggingSetup
{
    public static Serilog.ILogger CreateLogger()
    {
        var logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DeskSteward", "logs");

        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .MinimumLevel.Override(FeatureLog.SourcePrefix, FeatureLog.LevelSwitch)
            .WriteTo.File(
                Path.Combine(logDirectory, "desksteward-.log"),
                formatProvider: CultureInfo.InvariantCulture,
                rollingInterval: RollingInterval.Day,
                fileSizeLimitBytes: 1_048_576,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: 5)
            .CreateLogger();
    }
}
