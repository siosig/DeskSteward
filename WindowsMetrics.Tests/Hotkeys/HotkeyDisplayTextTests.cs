using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys;

/// <summary>Unit tests for the display strings of the hotkey settings screen.</summary>
public sealed class HotkeyDisplayTextTests
{
    private const int ModAlt = 0x1;
    private const int ModControl = 0x2;
    private const int ModShift = 0x4;
    private const int ModWin = 0x8;

    [Theory]
    [InlineData(0, "")]
    [InlineData(ModAlt, "Alt+")]
    [InlineData(ModWin | ModShift | ModAlt | ModControl, "Ctrl+Alt+Shift+Win+")]
    public void ModifiersToString_ListsModifiersInFixedOrder(int modifiers, string expected) =>
        Assert.Equal(expected, HotkeyDisplayText.ModifiersToString(modifiers));

    [Theory]
    [InlineData(0, "(未設定)")]
    [InlineData('A', "A")]
    [InlineData('9', "9")]
    [InlineData(0x70, "F1")]
    [InlineData(0x87, "F24")]
    [InlineData(0x0D, "Enter")]
    [InlineData(0x26, "↑")]
    [InlineData(512, "(マウス)")]
    [InlineData(0xBA, "VK_0xBA")]
    public void VkeyToString_ReturnsReadableName(int vkey, string expected) =>
        Assert.Equal(expected, HotkeyDisplayText.VkeyToString(vkey));

    [Fact]
    public void DescribeHotkey_ConcatenatesModifiersAndKey() =>
        Assert.Equal("Ctrl+A", HotkeyDisplayText.DescribeHotkey(new HotkeyEntry { Modifiers = ModControl, Vkey = 'A' }));

    [Theory]
    [InlineData(@"C:\tools\app.exe", "app.exe")]
    [InlineData("C:/tools/app.exe", "app.exe")]
    [InlineData("notepad.exe", "notepad.exe")]
    public void DescribeAction_LaunchEntry_ShowsFileName(string exe, string expected) =>
        Assert.Equal(expected, HotkeyDisplayText.DescribeAction(new HotkeyEntry { Exe = exe }));

    [Fact]
    public void DescribeAction_CommandEntry_ShowsCatalogLabel() =>
        Assert.Equal(CommandCatalog.LabelFor(9), HotkeyDisplayText.DescribeAction(new HotkeyEntry { Exe = string.Empty, Cmd = 9 }));

    [Fact]
    public void DescribeAction_NeitherExeNorCommand_ShowsUnset() =>
        Assert.Equal("(未設定)", HotkeyDisplayText.DescribeAction(new HotkeyEntry { Exe = string.Empty, Cmd = -1 }));

    [Fact]
    public void DescribeAction_MultipleCommands_ShowsCountAndGroupsAdjacentIds()
    {
        var entry = new HotkeyEntry();
        entry.SetCommands(
            [.. Enumerable.Range(0, 5).Select(_ => new HotkeyCommand { Cmd = 117 }), new HotkeyCommand { Cmd = 2 }],
            CommandSequence.DefaultIntervalMs);

        Assert.Equal(
            "6 件: 仮想デスクトップ: 前へ（Win+Ctrl+←） ×5 → 電源: シャットダウン",
            HotkeyDisplayText.DescribeAction(entry));
    }

    [Fact]
    public void DescribeStep_WithoutArgs_ShowsNumberAndLabel() =>
        Assert.Equal(
            $"1. {CommandCatalog.LabelFor(9)}",
            HotkeyDisplayText.DescribeStep(1, new HotkeyCommand { Cmd = 9 }));

    [Fact]
    public void DescribeStep_WithArgs_AppendsArgs() =>
        Assert.Equal(
            $"2. {CommandCatalog.LabelFor(9)}（引数: abc）",
            HotkeyDisplayText.DescribeStep(2, new HotkeyCommand { Cmd = 9, Args = "abc" }));
}
