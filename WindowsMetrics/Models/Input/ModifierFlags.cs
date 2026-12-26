namespace WindowsMetrics.Models.Input;

/// <summary>修飾キーのビット。値は Win32 の MOD_* と同じ。</summary>
public static class ModifierFlags
{
    public const int Alt = 1;
    public const int Control = 2;
    public const int Shift = 4;
    public const int Win = 8;
}
