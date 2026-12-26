using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Tests.Hotkeys;

using Rectangle = System.Drawing.Rectangle;

public sealed class SnapLayoutTests
{
    // A work area with an offset origin and odd width and height (verifies truncation when halving integers).
    private static readonly Rectangle WorkArea = new(-1921, 40, 1921, 1041);

    [Theory]
    [InlineData(29, -1921, 560, 960, 520)]
    [InlineData(30, -1921, 560, 1921, 520)]
    [InlineData(31, -961, 560, 960, 520)]
    [InlineData(32, -1921, 40, 960, 1041)]
    [InlineData(33, -961, 40, 960, 1041)]
    [InlineData(34, -1921, 40, 960, 520)]
    [InlineData(35, -1921, 40, 1921, 520)]
    [InlineData(36, -961, 40, 960, 520)]
    public void Place_EachCommandId_ReturnsExpectedRectangle(int id, int x, int y, int width, int height)
    {
        ScreenEdge? edge = ScreenEdgeLayout.FromCommandId(id);

        Assert.NotNull(edge);
        Assert.Equal(new Rectangle(x, y, width, height), ScreenEdgeLayout.Place(WorkArea, edge.Value));
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(28)]
    [InlineData(37)]
    [InlineData(int.MaxValue)]
    public void FromCommandId_OutsideSnapIds_ReturnsNull(int id) => Assert.Null(ScreenEdgeLayout.FromCommandId(id));
}
