namespace DeskSteward.Models.Input;

/// <summary>Tracks presses of the left, right, and generic Ctrl keys and reports changes in whether any of them is down.</summary>
/// <remarks>
/// Called directly from inside the low-level keyboard hook. Windows removes slow hooks, so it neither allocates nor throws.
/// </remarks>
public sealed class ControlKeyTracker
{
    private bool _left;
    private bool _right;
    private bool _generic;

    public bool IsDown => _left || _right || _generic;

    /// <summary>Returns true only when <see cref="IsDown"/> changes. Keys other than Ctrl do not change the state.</summary>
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
