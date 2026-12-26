using DeskSteward.Infrastructure.Hotkeys;
using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Tests.Hotkeys.Commands;

public sealed class VolumeCommandsTests
{
    // Verify only invalid arguments that never reach the audio API, so the volume of the real machine does not change.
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
