namespace WindowsMetrics.Services.Abstractions;

/// <summary>ウィンドウの位置と幅を保存・復元する。</summary>
public interface IWindowPositionStore
{
    WindowPosition? Load();
    void Save(WindowPosition position);
}

public readonly record struct WindowPosition(double Left, double Top, double Width);
