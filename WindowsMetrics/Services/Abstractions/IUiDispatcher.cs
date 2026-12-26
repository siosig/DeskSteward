namespace WindowsMetrics.Services.Abstractions;

/// <summary>UI スレッドで処理を実行し、完了を待てるようにする。</summary>
public interface IUiDispatcher
{
    Task InvokeAsync(Action action);
}
