namespace WindowsMetrics.Services.Abstractions.Priority;

public interface IECoreCpuInfo
{
    bool HasECores { get; }

    nint ECoreMask { get; }
}
