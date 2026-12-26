using WindowsMetrics.Models.Ime;

namespace WindowsMetrics.Tests.Ime;

public class ImeLanguageRulesTests
{
    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    [InlineData("cmd")]
    [InlineData("WindowsTerminal")]
    [InlineData("conhost")]
    [InlineData("wezterm-gui")]
    [InlineData("alacritty")]
    [InlineData("mintty")]
    [InlineData("PWSH")]
    public void IsTerminalProcess_Terminal_ReturnsTrue(string name) =>
        Assert.True(ImeLanguageRules.IsTerminalProcess(name));

    [Theory]
    [InlineData("")]
    [InlineData("notepad")]
    [InlineData("pwsh.exe")]
    public void IsTerminalProcess_Other_ReturnsFalse(string name) =>
        Assert.False(ImeLanguageRules.IsTerminalProcess(name));

    [Theory]
    [InlineData(0x0411, LanguageType.Japanese)]
    [InlineData(0x0409, LanguageType.English)]
    [InlineData(0x0412, LanguageType.English)]
    [InlineData(0, LanguageType.English)]
    public void GetLanguageType_MapsOnlyJapanese(int langId, LanguageType expected) =>
        Assert.Equal(expected, ImeLanguageRules.GetLanguageType(langId));
}
