namespace WindowsMetrics.Services.Abstractions.Features;

public interface IKurokoGuard
{
    bool TryHold();

    void Release();
}
