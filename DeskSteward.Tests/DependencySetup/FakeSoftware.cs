using System.Collections.Immutable;
using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

/// <summary>Stand-in for the installed software on the PC.</summary>
internal sealed class FakeSoftware : IInstalledSoftware
{
    public ImmutableArray<string> Runtimes { get; init; } = [];

    public Version? PawnIo { get; init; }

    public Dictionary<string, Version> Files { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    public ImmutableArray<string> GetDesktopRuntimeVersions() => Runtimes;

    public Version? GetPawnIoVersion() => PawnIo;

    public Version? GetFileVersion(string path) => Files.GetValueOrDefault(path);
}
