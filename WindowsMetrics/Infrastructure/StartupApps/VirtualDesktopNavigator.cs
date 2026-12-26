using WindowsMetrics.Infrastructure.DesktopPins;
using WindowsMetrics.Infrastructure.Interop;
using static WindowsMetrics.Infrastructure.DesktopPins.ShellCom;

namespace WindowsMetrics.Infrastructure.StartupApps;

/// <summary>
/// Gets virtual desktop numbers (Task View order, starting at 1) and moves to a specified number.
/// </summary>
internal static class VirtualDesktopNavigator
{
    private const int InvalidArg = unchecked((int)0x80070057);

    // GUIDs returned by windows that are set to "show on all desktops" (per app and per window).
    private static readonly Guid AppOnAllDesktopsId = new("BB64D5B7-4DE3-4AB2-A87C-DB7601AEA7DC");
    private static readonly Guid WindowOnAllDesktopsId = new("C2DDEA68-66F2-4CF9-8264-1BFD00FBBBAC");

    // All return an HRESULT and do not throw. Each call connects and releases.
    public static int GetCount(out int count)
    {
        int value = 0;
        int hr = WithShell((_, manager) => manager.GetCount(out value));
        count = hr >= 0 ? value : 0;
        return hr;
    }

    public static int GetDesktopNumber(nint hwnd, out int number, out bool isOnAllDesktops)
    {
        int found = 0;
        bool onAll = false;
        int hr = WithShell((_, manager) =>
        {
            int result = GetDesktopId(hwnd, out Guid id);
            if (result < 0)
            {
                return result;
            }

            onAll = id == AppOnAllDesktopsId || id == WindowOnAllDesktopsId;
            return onAll ? result : FindNumber(manager, id, out found);
        });
        number = hr >= 0 ? found : 0;
        isOnAllDesktops = hr >= 0 && onAll;
        return hr;
    }

    public static int MoveTo(nint hwnd, int number) => WithShell((provider, manager) =>
    {
        IObjectArray? desktops = null;
        IApplicationViewCollection? views = null;
        nint view = 0;
        nint desktop = 0;
        try
        {
            int hr = GetDesktops(manager, out desktops, out uint count);
            if (hr < 0)
            {
                return hr;
            }
            if (number < 1 || number > count)
            {
                return InvalidArg;
            }

            Guid viewsIid = typeof(IApplicationViewCollection).GUID;
            hr = provider.QueryService(viewsIid, viewsIid, out nint viewsPtr);
            if (hr < 0)
            {
                return hr;
            }

            views = Wrap<IApplicationViewCollection>(viewsPtr);
            hr = GetView(views, hwnd, out view);
            if (hr >= 0)
            {
                hr = desktops!.GetAt((uint)(number - 1), typeof(IVirtualDesktop).GUID, out desktop);
            }

            return hr < 0 ? hr : manager.MoveViewToDesktop(view, desktop);
        }
        finally
        {
            ReleasePointer(desktop);
            ReleasePointer(view);
            Release(views);
            Release(desktops);
        }
    });

    private static int WithShell(Func<IShellServiceProvider, IVirtualDesktopManagerInternal, int> call)
    {
        IShellServiceProvider? provider = null;
        IVirtualDesktopManagerInternal? manager = null;
        nint mtaCookie = 0;
        try
        {
            int hr = IncrementMtaUsage(out mtaCookie);
            if (hr < 0)
            {
                return hr;
            }

            hr = CreateInstance(
                VirtualDesktopShellIds.ImmersiveShellClsid, typeof(IShellServiceProvider).GUID, out nint providerPtr);
            if (hr < 0)
            {
                return hr;
            }

            provider = Wrap<IShellServiceProvider>(providerPtr);
            hr = provider.QueryService(
                VirtualDesktopShellIds.ManagerInternalServiceId,
                typeof(IVirtualDesktopManagerInternal).GUID,
                out nint managerPtr);
            if (hr < 0)
            {
                return hr;
            }

            manager = Wrap<IVirtualDesktopManagerInternal>(managerPtr);
            return call(provider, manager);
        }
        catch (Exception ex)
        {
            return ToFailure(ex);
        }
        finally
        {
            Release(manager);
            Release(provider);
            if (mtaCookie != 0)
            {
                _ = DecrementMtaUsage(mtaCookie);
            }
        }
    }

    private static int GetDesktopId(nint hwnd, out Guid desktopId)
    {
        desktopId = Guid.Empty;
        int hr = CreateInstance(
            VirtualDesktopShellIds.ManagerClsid, typeof(IVirtualDesktopManager).GUID, out nint ptr);
        if (hr < 0)
        {
            return hr;
        }

        IVirtualDesktopManager manager = Wrap<IVirtualDesktopManager>(ptr);
        try
        {
            return manager.GetWindowDesktopId(hwnd, out desktopId);
        }
        finally
        {
            Release(manager);
        }
    }

    /// <summary>The caller releases <paramref name="desktops"/> on success.</summary>
    private static int GetDesktops(IVirtualDesktopManagerInternal manager, out IObjectArray? desktops, out uint count)
    {
        desktops = null;
        count = 0;
        int hr = manager.GetDesktops(out nint arrayPtr);
        if (hr < 0)
        {
            return hr;
        }

        desktops = Wrap<IObjectArray>(arrayPtr);
        return desktops.GetCount(out count);
    }

    /// <summary>A GUID that is not in the list is treated as success with number 0.</summary>
    private static int FindNumber(IVirtualDesktopManagerInternal manager, Guid id, out int number)
    {
        number = 0;
        IObjectArray? desktops = null;
        try
        {
            int hr = GetDesktops(manager, out desktops, out uint count);
            for (uint index = 0; hr >= 0 && index < count && number == 0; index++)
            {
                hr = desktops!.GetAt(index, typeof(IVirtualDesktop).GUID, out nint desktopPtr);
                if (hr < 0)
                {
                    break;
                }

                IVirtualDesktop desktop = Wrap<IVirtualDesktop>(desktopPtr);
                try
                {
                    hr = desktop.GetId(out Guid desktopId);
                    if (hr >= 0 && desktopId == id)
                    {
                        number = (int)index + 1;
                    }
                }
                finally
                {
                    Release(desktop);
                }
            }

            return hr;
        }
        finally
        {
            Release(desktops);
        }
    }
}
