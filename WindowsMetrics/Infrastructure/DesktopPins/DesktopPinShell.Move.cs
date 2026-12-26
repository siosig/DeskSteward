using WindowsMetrics.Infrastructure.Interop;
using static WindowsMetrics.Infrastructure.DesktopPins.ShellCom;

namespace WindowsMetrics.Infrastructure.DesktopPins;

public sealed partial class DesktopPinShell
{
    /// <summary>
    /// Moves a window to the virtual desktop adjacent to the current one. Call after <see cref="Connect"/> succeeds.
    /// </summary>
    /// <param name="hwnd">The window to move.</param>
    /// <param name="direction">3 = left, 4 = right.</param>
    /// <returns>HRESULT. It is also a failure value if there is no adjacent desktop.</returns>
    public int MoveWindowToAdjacentDesktop(nint hwnd, uint direction)
    {
        IShellServiceProvider? provider = null;
        IVirtualDesktopManagerInternal? manager = null;
        nint view = 0;
        nint current = 0;
        nint target = 0;
        try
        {
            int hr = CreateInstance(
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
            hr = GetView(hwnd, out view);
            if (hr >= 0)
            {
                hr = manager.GetCurrentDesktop(out current);
            }

            if (hr >= 0)
            {
                hr = manager.GetAdjacentDesktop(current, direction, out target);
            }

            return hr < 0 ? hr : manager.MoveViewToDesktop(view, target);
        }
        catch (Exception ex)
        {
            return ToFailure(ex);
        }
        finally
        {
            ReleasePointer(view);
            ReleasePointer(current);
            ReleasePointer(target);
            Release(manager);
            Release(provider);
        }
    }
}
