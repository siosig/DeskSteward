namespace WindowsMetrics.Models.Input;

/// <summary>左右と共通の Ctrl の押下を追い、いずれかが押されているかの変化を知らせる。</summary>
/// <remarks>
/// 低レベルキーボードフックの中から直接呼ぶ。遅いフックは Windows に外されるので、割り当ても例外も起こさない。
/// </remarks>
public sealed class ControlKeyTracker
{
    private bool _left;
    private bool _right;
    private bool _generic;

    public bool IsDown => _left || _right || _generic;

    /// <summary><see cref="IsDown"/> が変化したときだけ true を返す。Ctrl 以外のキーは状態を変えない。</summary>
    public bool OnKey(uint vkCode, bool isKeyUp)
    {
        bool before = IsDown;
        switch (vkCode)
        {
            case VirtualKeys.LControl:
                _left = !isKeyUp;
                break;
            case VirtualKeys.RControl:
                _right = !isKeyUp;
                break;
            case VirtualKeys.Control:
                _generic = !isKeyUp;
                break;
            default:
                return false;
        }

        return before != IsDown;
    }

    public void Reset()
    {
        _left = false;
        _right = false;
        _generic = false;
    }
}
