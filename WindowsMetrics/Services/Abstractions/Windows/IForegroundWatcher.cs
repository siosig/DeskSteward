namespace WindowsMetrics.Services.Abstractions.Windows;

public interface IForegroundWatcher
{
    bool IsRunning { get; }

    /// <summary>Call on the feature thread; the notification arrives there.</summary>
    IDisposable Subscribe(Action onForegroundChanged);
}
