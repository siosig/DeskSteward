using Microsoft.Win32;
using WindowsMetrics.Infrastructure.Desktop;

namespace WindowsMetrics.Tests;

public sealed class VirtualDesktopReaderTests : IDisposable
{
    private const string TestRegPath = @"Software\WindowsMetricsTests_VirtualDesktops";

    private static readonly Guid First = new("15c7a87d-bbba-486c-a9d8-1c888cb4828d");
    private static readonly Guid Second = new("8826bea0-70fa-45e3-a457-07c4647a5cca");

    public VirtualDesktopReaderTests()
    {
        Registry.CurrentUser.DeleteSubKeyTree(TestRegPath, throwOnMissingSubKey: false);
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(TestRegPath, throwOnMissingSubKey: false);
    }

    private static void WriteDesktops(Guid current, params Guid[] ids)
    {
        using var key = Registry.CurrentUser.CreateSubKey(TestRegPath);
        key.SetValue("VirtualDesktopIDs", ids.SelectMany(g => g.ToByteArray()).ToArray(), RegistryValueKind.Binary);
        key.SetValue("CurrentVirtualDesktop", current.ToByteArray(), RegistryValueKind.Binary);
    }

    private static void WriteName(Guid id, string name)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"{TestRegPath}\Desktops\{id:B}");
        key.SetValue("Name", name);
    }

    [Fact]
    public void ReadCurrentName_WithUserDefinedName_ReturnsThatName()
    {
        WriteDesktops(Second, First, Second);
        WriteName(Second, "開発");

        Assert.Equal("開発", new VirtualDesktopReader(TestRegPath).ReadCurrentName());
    }

    [Fact]
    public void ReadCurrentName_WithoutName_ReturnsPositionalName()
    {
        WriteDesktops(Second, First, Second);

        Assert.Equal("デスクトップ 2", new VirtualDesktopReader(TestRegPath).ReadCurrentName());
    }

    [Fact]
    public void ReadCurrentName_WithoutRegistryKey_ReturnsNull()
    {
        Assert.Null(new VirtualDesktopReader(TestRegPath).ReadCurrentName());
    }

    [Fact]
    public void ReadCurrentName_WhenCurrentIsNotListed_ReturnsNull()
    {
        WriteDesktops(Second, First);

        Assert.Null(new VirtualDesktopReader(TestRegPath).ReadCurrentName());
    }
}
