namespace WindowsMetrics.Infrastructure.Power;

/// <summary>Sends the <c>/powertoggle</c> request to the resident instance through a named event.</summary>
public static class PowerToggleSignal
{
    public const string EventName = "WindowsMetrics_PowerToggle";

    /// <summary>Returns false if no instance is listening.</summary>
    public static bool TrySignal(string eventName = EventName)
    {
        if (!EventWaitHandle.TryOpenExisting(eventName, out EventWaitHandle? handle))
        {
            return false;
        }

        using (handle)
        {
            handle.Set();
        }

        return true;
    }
}
