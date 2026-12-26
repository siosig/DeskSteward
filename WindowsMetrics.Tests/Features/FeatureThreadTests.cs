using WindowsMetrics.Infrastructure.Threading;

namespace WindowsMetrics.Tests.Features;

public sealed class FeatureThreadTests
{
    [Fact]
    public async Task InvokeAsync_RunsOnNamedBackgroundStaThread()
    {
        using var sut = new FeatureThread();

        var (apartment, name, isBackground) = await sut.InvokeAsync(() => (
            Thread.CurrentThread.GetApartmentState(),
            Thread.CurrentThread.Name,
            Thread.CurrentThread.IsBackground));

        Assert.Equal(ApartmentState.STA, apartment);
        Assert.Equal("WindowsMetrics.Features", name);
        Assert.True(isBackground);
    }

    [Fact]
    public async Task InvokeAsync_Action_PutsExceptionOnTask()
    {
        using var sut = new FeatureThread();
        Action fail = () => throw new InvalidOperationException("boom");

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.InvokeAsync(fail));
    }

    [Fact]
    public async Task InvokeAsync_Func_PutsExceptionOnTask()
    {
        using var sut = new FeatureThread();
        Func<int> fail = () => throw new InvalidOperationException("boom");

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.InvokeAsync(fail));
    }

    [Fact]
    public async Task Post_ActionThrows_ThreadKeepsRunning()
    {
        using var sut = new FeatureThread();

        sut.Post(() => throw new InvalidOperationException("boom"));
        var result = await sut.InvokeAsync(() => 1);

        Assert.Equal(1, result);
    }

    [Fact]
    public async Task Post_AfterDispose_IsIgnored()
    {
        var sut = new FeatureThread();
        await sut.InvokeAsync(() => { });
        sut.Dispose();
        var ran = false;

        sut.Post(() => ran = true);
        sut.Dispose();

        Assert.False(ran);
    }
}
