using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Tests.StartupApps;

public sealed class StartupAppTextTests
{
    [Theory]
    [InlineData(StartupAppState.NotRun, "—", false)]
    [InlineData(StartupAppState.Waiting, "ウィンドウ待ち", false)]
    [InlineData(StartupAppState.Launched, "起動済み", false)]
    [InlineData(StartupAppState.AlreadyRunning, "起動中のため省略", false)]
    [InlineData(StartupAppState.Placed, "配置済み", false)]
    [InlineData(StartupAppState.PlacedWithoutDesktop, "座標のみ配置", true)]
    [InlineData(StartupAppState.FileNotFound, "ファイルなし", true)]
    [InlineData(StartupAppState.ElevationRequired, "管理者権限が必要", true)]
    [InlineData(StartupAppState.LaunchFailed, "起動失敗", true)]
    [InlineData(StartupAppState.WindowNotFound, "ウィンドウなし", true)]
    [InlineData(StartupAppState.AccessDenied, "操作不可（権限）", true)]
    [InlineData(StartupAppState.NotKept, "配置できず", true)]
    public void State_HasTextAndFailureFlag(StartupAppState state, string text, bool isFailure)
    {
        Assert.Equal(text, StartupAppText.ForState(state));
        Assert.Equal(isFailure, StartupAppText.IsFailure(state));
    }

    [Fact]
    public void ForPlacement_Null_IsUnsaved() => Assert.Equal("未保存", StartupAppText.ForPlacement(null));

    [Theory]
    [InlineData(1, WindowShowState.Normal, "デスクトップ 1 / (0, 0) / 1362×792 / 通常")]
    [InlineData(2, WindowShowState.Maximized, "デスクトップ 2 / (0, 0) / 1362×792 / 最大化")]
    [InlineData(0, WindowShowState.Minimized, "デスクトップ指定なし / (0, 0) / 1362×792 / 最小化")]
    public void ForPlacement_FormatsSavedPlacement(int desktop, WindowShowState state, string expected) =>
        Assert.Equal(expected, StartupAppText.ForPlacement(
            new WindowPlacement { Desktop = desktop, Width = 1362, Height = 792, State = state }));

    [Theory]
    [InlineData(PlacementCaptureError.NotRunning, "対象のプログラムが起動していません。起動して配置してから押してください。")]
    [InlineData(PlacementCaptureError.WindowNotFound, "対象のウィンドウが見つかりません。トレイに格納されている場合は、ウィンドウを表示してください。")]
    [InlineData(PlacementCaptureError.ReadFailed, "ウィンドウの配置を取得できませんでした。")]
    public void ForCaptureError_ReturnsMessage(PlacementCaptureError error, string expected) =>
        Assert.Equal(expected, StartupAppText.ForCaptureError(error));
}
