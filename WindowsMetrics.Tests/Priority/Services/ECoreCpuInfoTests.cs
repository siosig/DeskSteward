using WindowsMetrics.Infrastructure.Priority;

namespace WindowsMetrics.Tests.Priority.Services;

/// <summary>The result depends on the host CPU, so only checks that hold on any machine are done.</summary>
public sealed class ECoreCpuInfoTests
{
    [Fact]
    public void Detect_CompletesWithoutThrowing() =>
        Assert.Null(Record.Exception(() => _ = new ECoreCpuInfo().HasECores));

    [Fact]
    public void NonHybridCpu_HasZeroMaskAndCount()
    {
        var info = new ECoreCpuInfo();
        if (!info.HasECores)
        {
            Assert.Equal((nint)0, info.ECoreMask);
            Assert.Equal(0, info.ECoreCount);
        }
    }

    [Fact]
    public void HybridCpu_ExposesNonZeroMaskAndCounts()
    {
        var info = new ECoreCpuInfo();
        if (info.HasECores)
        {
            Assert.NotEqual((nint)0, info.ECoreMask);
            Assert.True(info.ECoreCount > 0);
            Assert.True(info.PCoreCount > 0);
        }
    }
}
