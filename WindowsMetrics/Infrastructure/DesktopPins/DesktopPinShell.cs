using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Services.Abstractions.DesktopPins;
using WindowsMetrics.Services.Abstractions.Windows;
using static WindowsMetrics.Infrastructure.DesktopPins.ShellCom;

namespace WindowsMetrics.Infrastructure.DesktopPins;

/// <summary>
/// Implementation of <see cref="IDesktopPinShell"/> that uses the private shell COM of virtual desktops.
/// Reference:https://learn.microsoft.com/dotnet/standard/native-interop/tutorial-comwrappers
/// </summary>
public sealed partial class DesktopPinShell(IWindowFinder windows) : IDesktopPinShell
{
    private IApplicationViewCollection? _views;
    private IVirtualDesktopPinnedApps? _pinnedApps;
    private nint _mtaCookie;

    public int Connect(out DesktopPinConnectStage failedStage)
    {
        failedStage = DesktopPinConnectStage.None;
        if (_views is not null && _pinnedApps is not null)
        {
            return 0;
        }

        DesktopPinConnectStage stage = DesktopPinConnectStage.Activate;
        IShellServiceProvider? provider = null;
        try
        {
            // Called from a timer thread, so the COM apartment (MTA) is kept for the lifetime of this object.
            // https://learn.microsoft.com/windows/win32/api/combaseapi/nf-combaseapi-coincrementmtausage
            int hr = 0;
            if (_mtaCookie == 0)
            {
                hr = IncrementMtaUsage(out _mtaCookie);
            }

            if (hr >= 0)
            {
                Guid providerIid = typeof(IShellServiceProvider).GUID;
                hr = CreateInstance(VirtualDesktopShellIds.ImmersiveShellClsid, providerIid, out nint providerPtr);
                if (hr >= 0)
                {
                    provider = Wrap<IShellServiceProvider>(providerPtr);
                    stage = DesktopPinConnectStage.QueryService;

                    Guid viewsIid = typeof(IApplicationViewCollection).GUID;
                    hr = provider.QueryService(viewsIid, viewsIid, out nint viewsPtr);
                    if (hr >= 0)
                    {
                        _views = Wrap<IApplicationViewCollection>(viewsPtr);
                        hr = provider.QueryService(
                            VirtualDesktopShellIds.PinnedAppsServiceId,
                            typeof(IVirtualDesktopPinnedApps).GUID,
                            out nint pinnedPtr);
                        if (hr >= 0)
                        {
                            _pinnedApps = Wrap<IVirtualDesktopPinnedApps>(pinnedPtr);
                            return 0;
                        }
                    }
                }
            }

            Disconnect();
            failedStage = stage;
            return hr;
        }
        catch (Exception ex)
        {
            Disconnect();
            failedStage = stage;
            return ToFailure(ex);
        }
        finally
        {
            Release(provider);
        }
    }

    public void Disconnect()
    {
        Release(_views);
        _views = null;
        Release(_pinnedApps);
        _pinnedApps = null;
    }

    public int GetAppUserModelId(nint hwnd, out string? appUserModelId)
    {
        appUserModelId = null;
        IApplicationView? view = null;
        try
        {
            int hr = GetView(hwnd, out nint viewPtr);
            if (hr < 0)
            {
                return hr;
            }

            view = Wrap<IApplicationView>(viewPtr);
            hr = view.GetAppUserModelId(out nint idPtr);
            if (hr >= 0 && idPtr != 0)
            {
                appUserModelId = Marshal.PtrToStringUni(idPtr);
                Marshal.FreeCoTaskMem(idPtr);
            }
            return hr;
        }
        catch (Exception ex)
        {
            return ToFailure(ex);
        }
        finally
        {
            Release(view);
        }
    }

    public int IsWindowPinned(nint hwnd, out bool pinned)
    {
        int value = 0;
        int hr = WithView(hwnd, (apps, view) => apps.IsViewPinned(view, out value));
        pinned = hr >= 0 && value != 0;
        return hr;
    }

    public int PinWindow(nint hwnd) => WithView(hwnd, (apps, view) => apps.PinView(view));

    public int UnpinWindow(nint hwnd) => WithView(hwnd, (apps, view) => apps.UnpinView(view));

    public bool IsWindowOwnedBy(nint hwnd, string processName) => string.Equals(
        CppTrim.StripExeAndTrim(windows.GetProcessNameByHwnd(hwnd)),
        processName,
        StringComparison.OrdinalIgnoreCase);

    private int WithView(nint hwnd, Func<IVirtualDesktopPinnedApps, nint, int> call)
    {
        if (_pinnedApps is null)
        {
            return DesktopPinHResults.ObjectNotConnected;
        }

        try
        {
            int hr = GetView(hwnd, out nint viewPtr);
            if (hr < 0)
            {
                return hr;
            }

            try
            {
                return call(_pinnedApps, viewPtr);
            }
            finally
            {
                Marshal.Release(viewPtr);
            }
        }
        catch (Exception ex)
        {
            return ToFailure(ex);
        }
    }

    /// <summary>Returns the window's IApplicationView. The caller releases it on success.</summary>
    private int GetView(nint hwnd, out nint typedPtr)
    {
        typedPtr = 0;
        return _views is null
            ? DesktopPinHResults.ObjectNotConnected
            : ShellCom.GetView(_views, hwnd, out typedPtr);
    }

    public int IsAppIdPinned(string appUserModelId, out bool pinned)
    {
        pinned = false;
        if (_pinnedApps is null)
        {
            return DesktopPinHResults.ObjectNotConnected;
        }

        try
        {
            int hr = _pinnedApps.IsAppIdPinned(appUserModelId, out int value);
            pinned = hr >= 0 && value != 0;
            return hr;
        }
        catch (Exception ex)
        {
            return ToFailure(ex);
        }
    }

    public int PinAppId(string appUserModelId)
    {
        if (_pinnedApps is null)
        {
            return DesktopPinHResults.ObjectNotConnected;
        }

        try
        {
            return _pinnedApps.PinAppID(appUserModelId);
        }
        catch (Exception ex)
        {
            return ToFailure(ex);
        }
    }

    public int UnpinAppId(string appUserModelId)
    {
        if (_pinnedApps is null)
        {
            return DesktopPinHResults.ObjectNotConnected;
        }

        try
        {
            return _pinnedApps.UnpinAppID(appUserModelId);
        }
        catch (Exception ex)
        {
            return ToFailure(ex);
        }
    }

    public void Dispose()
    {
        Disconnect();
        if (_mtaCookie != 0)
        {
            _ = DecrementMtaUsage(_mtaCookie);
            _mtaCookie = 0;
        }
    }
}
