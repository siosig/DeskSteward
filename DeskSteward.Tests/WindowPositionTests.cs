using Microsoft.Win32;
using DeskSteward.Infrastructure.Settings;
using DeskSteward.Services.Abstractions;

namespace DeskSteward.Tests;

public sealed class WindowPositionTests : IDisposable
{
    // A dedicated key so the user's actual settings are not overwritten.
    private const string TestRegPath = @"Software\DeskStewardTests_WindowPosition";

    public WindowPositionTests()
    {
        Registry.CurrentUser.DeleteSubKeyTree(TestRegPath, throwOnMissingSubKey: false);
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(TestRegPath, throwOnMissingSubKey: false);
    }

    [Fact]
    public void Save_FractionalValues_WritesTruncatedDWords()
    {
        new WindowPositionStore(TestRegPath).Save(new WindowPosition(10.9, -20.9, 320.7));

        using var key = Registry.CurrentUser.OpenSubKey(TestRegPath);
        Assert.NotNull(key);
        Assert.Equal(RegistryValueKind.DWord, key.GetValueKind("Left"));
        Assert.Equal(RegistryValueKind.DWord, key.GetValueKind("Top"));
        Assert.Equal(RegistryValueKind.DWord, key.GetValueKind("Width"));
        Assert.Equal(10, key.GetValue("Left"));
        Assert.Equal(-20, key.GetValue("Top"));
        Assert.Equal(320, key.GetValue("Width"));
    }

    [Fact]
    public void Load_WidthMissing_ReturnsDefaultWidth()
    {
        using (var key = Registry.CurrentUser.CreateSubKey(TestRegPath))
        {
            key.SetValue("Left", 10, RegistryValueKind.DWord);
            key.SetValue("Top", 20, RegistryValueKind.DWord);
        }

        var position = new WindowPositionStore(TestRegPath).Load();

        Assert.Equal(new WindowPosition(10, 20, 300), position);
    }

    [Theory]
    [InlineData("Left")]
    [InlineData("Top")]
    public void Load_CoordinateMissing_ReturnsNull(string missingName)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(TestRegPath))
        {
            key.SetValue("Left", 10, RegistryValueKind.DWord);
            key.SetValue("Top", 20, RegistryValueKind.DWord);
            key.SetValue("Width", 320, RegistryValueKind.DWord);
            key.DeleteValue(missingName);
        }

        Assert.Null(new WindowPositionStore(TestRegPath).Load());
    }
}
