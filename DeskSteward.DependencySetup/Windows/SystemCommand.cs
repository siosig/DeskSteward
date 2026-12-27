using System.ComponentModel;
using System.Diagnostics;

namespace DeskSteward.DependencySetup;

internal static class SystemCommand
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Standard output of the command, or null when it exits with a non-zero code.</summary>
    public static byte[]? TryReadOutput(string fileName, params ReadOnlySpan<string> arguments)
    {
        var startInfo = StartInfo(fileName, arguments);
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;

        try
        {
            using var process = Process.Start(startInfo)!;
            using var output = new MemoryStream();
            var reading = Task.WhenAll(
                process.StandardOutput.BaseStream.CopyToAsync(output),
                process.StandardError.BaseStream.CopyToAsync(Stream.Null));
            if (!process.WaitForExit(Timeout) || !reading.Wait(Timeout))
            {
                process.Kill(entireProcessTree: true);
                throw new DependencySetupException(
                    $"{fileName} did not finish within {Timeout.TotalSeconds:0} seconds.", SetupRemedies.CheckLog);
            }

            return process.ExitCode == 0 ? output.ToArray() : null;
        }
        catch (Win32Exception e)
        {
            throw new DependencySetupException($"{fileName} could not be run.", SetupRemedies.CheckLog, e);
        }
    }

    public static void Run(string fileName, params ReadOnlySpan<string> arguments)
    {
        var startInfo = StartInfo(fileName, arguments);

        try
        {
            using var process = Process.Start(startInfo)!;
            if (!process.WaitForExit(Timeout))
            {
                process.Kill(entireProcessTree: true);
                throw new DependencySetupException(
                    $"{fileName} did not finish within {Timeout.TotalSeconds:0} seconds.", SetupRemedies.CheckLog);
            }

            if (process.ExitCode != 0)
            {
                throw new DependencySetupException(
                    $"{fileName} exited with code {process.ExitCode}.", SetupRemedies.CheckLog);
            }
        }
        catch (Win32Exception e)
        {
            throw new DependencySetupException($"{fileName} could not be run.", SetupRemedies.CheckLog, e);
        }
    }

    private static ProcessStartInfo StartInfo(string fileName, ReadOnlySpan<string> arguments)
    {
        // The absolute path keeps an elevated process from running a planted executable.
        var startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, fileName))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }
}
