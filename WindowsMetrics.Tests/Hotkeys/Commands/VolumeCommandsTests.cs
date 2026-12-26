using WindowsMetrics.Infrastructure.Hotkeys;
using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys.Commands;

public sealed class VolumeCommandsTests
{
    // 音量が実機で変わらないよう、音声の API に届かない不正な引数だけを確かめる。
    [Theory]
    [InlineData("")]
    [InlineData("X")]
    [InlineData("AB")]
    [InlineData("V")]
    [InlineData("Vx")]
    [InlineData("V+")]
    [InlineData("V+x")]
    [InlineData("V-")]
    [InlineData("V-x")]
    public void ExecuteVolumeCommand_MalformedInput_ReturnsApiCallFailedWithoutTouchingAudioApi(string param)
    {
        CommandError? result = new VolumeCommands().ExecuteVolumeCommand(param);

        Assert.Equal(CommandError.ApiCallFailed, result);
    }
}
