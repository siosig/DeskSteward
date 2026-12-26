using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.DesktopPins;

namespace WindowsMetrics.Infrastructure.DesktopPins;

/// <summary>
/// Helpers shared by the classes that use shell COM.
/// Reference:https://learn.microsoft.com/dotnet/standard/native-interop/tutorial-comwrappers
/// </summary>
internal static partial class ShellCom
{
    private const uint ClsctxAll = 0x17;

    // ComWrappers implementation. It may be reused across types.
    private static readonly StrategyBasedComWrappers ComWrapperStrategy = new();

    /// <summary>Wraps a raw pointer and releases the original reference.</summary>
    public static T Wrap<T>(nint ptr) where T : class
    {
        try
        {
            return (T)ComWrapperStrategy.GetOrCreateObjectForComInstance(ptr, CreateObjectFlags.UniqueInstance);
        }
        finally
        {
            Marshal.Release(ptr);
        }
    }

    public static void Release(object? comObject)
    {
        if (comObject is ComObject wrapper)
        {
            wrapper.FinalRelease();
        }
    }

    public static void ReleasePointer(nint ptr)
    {
        if (ptr != 0)
        {
            Marshal.Release(ptr);
        }
    }

    public static int CreateInstance(in Guid clsid, in Guid iid, out nint ptr) =>
        CoCreateInstance(clsid, 0, ClsctxAll, iid, out ptr);

    /// <summary>Returns the window's IApplicationView. The caller releases it on success.</summary>
    public static int GetView(IApplicationViewCollection views, nint hwnd, out nint view)
    {
        view = 0;
        int hr = views.GetViewForHwnd(hwnd, out nint viewPtr);
        if (hr < 0)
        {
            return hr;
        }
        if (viewPtr == 0)
        {
            return DesktopPinHResults.ElementNotFound;
        }

        // The vtable layout of a view whose IID does not match is unknown, so no slot is called.
        Guid viewIid = typeof(IApplicationView).GUID;
        try
        {
            return Marshal.QueryInterface(viewPtr, in viewIid, out view);
        }
        finally
        {
            Marshal.Release(viewPtr);
        }
    }

    public static int ToFailure(Exception ex) => ex.HResult < 0 ? ex.HResult : DesktopPinHResults.Fail;

    // https://learn.microsoft.com/windows/win32/api/combaseapi/nf-combaseapi-coincrementmtausage
    public static int IncrementMtaUsage(out nint cookie) => CoIncrementMTAUsage(out cookie);

    public static int DecrementMtaUsage(nint cookie) => CoDecrementMTAUsage(cookie);

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid rclsid, nint pUnkOuter, uint dwClsContext, in Guid riid, out nint ppv);

    [LibraryImport("ole32.dll")]
    private static partial int CoIncrementMTAUsage(out nint pCookie);

    [LibraryImport("ole32.dll")]
    private static partial int CoDecrementMTAUsage(nint cookie);
}
