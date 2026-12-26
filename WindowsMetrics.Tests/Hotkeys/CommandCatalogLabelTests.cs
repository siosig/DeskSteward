using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys;

/// <summary>Confirms that internal command display names describe the actual behavior and shortcut.</summary>
public sealed class CommandCatalogLabelTests
{
    [Theory]
    [InlineData(230, "次のモニターへ移動（Win+Shift+→）")]
    [InlineData(231, "前のモニターへ移動（Win+Shift+←）")]
    [InlineData(232, "左半分にスナップ（Win+←）")]
    [InlineData(233, "右半分にスナップ（Win+→）")]
    [InlineData(234, "元に戻す／最小化（Win+↓）")]
    [InlineData(235, "縦方向に最大化（Win+Shift+↑）")]
    [InlineData(7, "最大化／元に戻す（Win+↑／Win+↓）")]
    [InlineData(9, "閉じる（Alt+F4）")]
    [InlineData(63, "画面ロック（Win+L）")]
    [InlineData(81, "デスクトップ表示（Win+D）")]
    [InlineData(116, "次へ（Win+Ctrl+→）")]
    [InlineData(44, "右クリック")]
    [InlineData(113, "プリンターの設定")]
    public void LabelFor_DescribesActualBehaviorAndShortcut(int id, string expectedSuffix) => Assert.EndsWith(expectedSuffix, CommandCatalog.LabelFor(id), StringComparison.Ordinal);

    [Theory]
    [InlineData(236, "ウィンドウを次へ移動")]
    [InlineData(237, "ウィンドウを前へ移動")]
    [InlineData(238, "ウィンドウを次へ移動して切り替え")]
    [InlineData(239, "ウィンドウを前へ移動して切り替え")]
    public void LabelFor_VirtualDesktopWindowMove(int id, string expectedSuffix) => Assert.EndsWith(expectedSuffix, CommandCatalog.LabelFor(id), StringComparison.Ordinal);
}
