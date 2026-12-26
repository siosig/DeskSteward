namespace WindowsMetrics.Services.Abstractions;

/// <summary>現在の仮想デスクトップ名を読む。分からなければ null。</summary>
public interface IVirtualDesktopReader
{
    string? ReadCurrentName();
}
