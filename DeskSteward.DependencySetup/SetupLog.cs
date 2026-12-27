using System.Globalization;
using System.Text;

namespace DeskSteward.DependencySetup;

internal sealed record SetupFolders(string ProgramFiles, string ProgramFilesX86, string LogFolder);

internal sealed class SetupLog : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly TimeProvider _time;

    public SetupLog(string logFolder, string command, TimeProvider time)
    {
        _time = time;
        Directory.CreateDirectory(logFolder);
        var stamp = time.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        Path = System.IO.Path.Combine(logFolder, $"dependency-setup-{stamp}-{command}.log");
        _writer = new StreamWriter(Path, append: true, new UTF8Encoding(false)) { AutoFlush = true };
    }

    public string Path { get; }

    public void Info(string message) => Write("INF", message);

    public void Warn(string message) => Write("WRN", message);

    public void Error(string message, Exception? exception = null) =>
        Write("ERR", exception is null ? message : $"{message}{Environment.NewLine}{exception}");

    public void Dispose() => _writer.Dispose();

    private void Write(string level, string message) =>
        _writer.WriteLine($"{_time.GetLocalNow().ToString("O", CultureInfo.InvariantCulture)} [{level}] {message}");
}
