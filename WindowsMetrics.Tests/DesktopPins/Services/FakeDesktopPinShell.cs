using WindowsMetrics.Services.Abstractions.DesktopPins;

namespace WindowsMetrics.Tests.DesktopPins.Services;

/// <summary>Fake shell that records calls and returns the scripted HRESULTs in order. Succeeds if the script is empty.</summary>
internal sealed class FakeDesktopPinShell : IDesktopPinShell
{
    public List<string> Calls { get; } = [];

    public Queue<(int HResult, DesktopPinConnectStage Stage)> ConnectResults { get; } = new();

    public Queue<int> AppIdResults { get; } = new();

    public Queue<int> IsPinnedResults { get; } = new();

    public Queue<int> PinResults { get; } = new();

    public Queue<int> UnpinResults { get; } = new();

    public HashSet<string> Pinned { get; } = [with(StringComparer.Ordinal)];

    public string? AppId { get; set; } = "App.Id";

    public int Count(string call) => Calls.Count(c => c == call);

    public int Connect(out DesktopPinConnectStage failedStage)
    {
        Calls.Add("Connect");
        (int hr, failedStage) = ConnectResults.TryDequeue(out (int HResult, DesktopPinConnectStage Stage) result) ? result : (0, DesktopPinConnectStage.None);
        return hr;
    }

    public void Disconnect() => Calls.Add("Disconnect");

    public int GetAppUserModelId(nint hwnd, out string? appUserModelId)
    {
        Calls.Add("GetAppUserModelId");
        int hr = Next(AppIdResults);
        appUserModelId = hr >= 0 ? AppId : null;
        return hr;
    }

    public int IsAppIdPinned(string appUserModelId, out bool pinned)
    {
        Calls.Add("IsAppIdPinned");
        int hr = Next(IsPinnedResults);
        pinned = hr >= 0 && Pinned.Contains(appUserModelId);
        return hr;
    }

    public int PinAppId(string appUserModelId)
    {
        Calls.Add("PinAppId");
        int hr = Next(PinResults);
        if (hr >= 0)
        {
            Pinned.Add(appUserModelId);
        }
        return hr;
    }

    public int UnpinAppId(string appUserModelId)
    {
        Calls.Add("UnpinAppId");
        int hr = Next(UnpinResults);
        if (hr >= 0)
        {
            Pinned.Remove(appUserModelId);
        }
        return hr;
    }

    public HashSet<nint> PinnedWindows { get; } = [];

    public HashSet<nint> ClosedWindows { get; } = [];

    public int IsWindowPinned(nint hwnd, out bool pinned)
    {
        Calls.Add("IsWindowPinned");
        pinned = PinnedWindows.Contains(hwnd);
        return 0;
    }

    public int PinWindow(nint hwnd)
    {
        Calls.Add("PinWindow");
        PinnedWindows.Add(hwnd);
        return 0;
    }

    public int UnpinWindow(nint hwnd)
    {
        Calls.Add("UnpinWindow");
        PinnedWindows.Remove(hwnd);
        return 0;
    }

    public bool IsWindowOwnedBy(nint hwnd, string processName) => !ClosedWindows.Contains(hwnd);

    public void Dispose() => Calls.Add("Dispose");

    private static int Next(Queue<int> queue) => queue.TryDequeue(out int hr) ? hr : 0;
}
