using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class PrerequisiteItemTests
{
    [Theory]
    [InlineData(true, "11.0.0")]
    [InlineData(true, "10.0.1", "11.0.1")]
    [InlineData(false, "10.0.1", "11.0.0-preview.1")]
    [InlineData(false)]
    public void Check_DesktopRuntimeVersions_ReadyOnlyForReleasedMajor11(bool ready, params string[] versions)
    {
        var result = new RuntimeItem(new FakeSoftware { Runtimes = [.. versions] }).Check();

        Assert.Equal(".NET 11 Desktop Runtime", result.Item);
        Assert.Equal(ready ? ItemStatus.Ready : ItemStatus.Failed, result.Status);
        Assert.Equal(!ready, result.Remedy is not null);
    }

    [Theory]
    [InlineData("2.0.0", true)]
    [InlineData("2.2.0.0", true)]
    [InlineData("1.9.9", false)]
    [InlineData(null, false)]
    public void Check_PawnIoVersion_NeedsAtLeastTwo(string? version, bool ready)
    {
        var software = new FakeSoftware { PawnIo = version is null ? null : Version.Parse(version) };

        Assert.Equal(ready ? ItemStatus.Ready : ItemStatus.Failed, new PawnIoItem(software).Check().Status);
    }
}
