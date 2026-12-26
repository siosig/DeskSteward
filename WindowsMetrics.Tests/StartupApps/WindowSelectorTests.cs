using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Tests.StartupApps;

public sealed class WindowSelectorTests
{
    private static readonly IReadOnlySet<nint> None = new HashSet<nint>();

    private static AppWindow Framed(nint hwnd) => new(hwnd, "app.exe", HasFrame: true);

    private static AppWindow Frameless(nint hwnd) => new(hwnd, "app.exe", HasFrame: false);

    [Fact]
    public void Select_PrefersFramedOverEligibleFrameless() =>
        Assert.Equal(2, WindowSelector.Select([Frameless(1), Framed(2)], 1, new HashSet<nint> { 1 })?.Hwnd);

    [Fact]
    public void Select_ReturnsFirstFramedWithoutPrevious() =>
        Assert.Equal(1, WindowSelector.Select([Framed(1), Framed(2)], 0, None)?.Hwnd);

    [Fact]
    public void Select_KeepsPreviousFramed() =>
        Assert.Equal(2, WindowSelector.Select([Framed(1), Framed(2)], 2, None)?.Hwnd);

    [Fact]
    public void Select_ReturnsOnlyEligibleFrameless() =>
        Assert.Equal(2, WindowSelector.Select([Frameless(1), Frameless(2)], 1, new HashSet<nint> { 2 })?.Hwnd);

    [Fact]
    public void Select_KeepsPreviousEligibleFrameless() =>
        Assert.Equal(2, WindowSelector.Select([Frameless(1), Frameless(2)], 2, new HashSet<nint> { 1, 2 })?.Hwnd);

    [Fact]
    public void Select_ReturnsNullWhenNothingQualifies()
    {
        Assert.Null(WindowSelector.Select([Frameless(1)], 1, None));
        Assert.Null(WindowSelector.Select([], 0, None));
    }
}
