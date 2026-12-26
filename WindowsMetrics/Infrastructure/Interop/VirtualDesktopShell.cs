using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace WindowsMetrics.Infrastructure.Interop;

// Undocumented shell COM for virtual desktops. There is no public documentation, and it may change with Windows updates.
// Reference implementation: https://github.com/MScholtes/VirtualDesktop/blob/master/VirtualDesktop11-24H2.cs
// Source-generated COM: https://learn.microsoft.com/dotnet/standard/native-interop/comwrappers-source-generation
// The declaration order of methods is the vtable slot order. Changing the order calls a different method.

internal static class VirtualDesktopShellIds
{
    public static readonly Guid ImmersiveShellClsid = new("C2F03A33-21F5-47FA-B4BB-156362A2F239");
    public static readonly Guid ManagerInternalServiceId = new("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
    public static readonly Guid PinnedAppsServiceId = new("B5A399E7-1C87-46B8-88E9-FC5747B171BD");
    public static readonly Guid ManagerClsid = new("AA509086-5CA9-4C25-8F95-589D3C07B48A");
}

/// <summary>The shell's IServiceProvider (named to avoid a collision with System.IServiceProvider).</summary>
[GeneratedComInterface]
[Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
internal partial interface IShellServiceProvider
{
    [PreserveSig] int QueryService(in Guid serviceId, in Guid riid, out nint ppv);
}

[GeneratedComInterface]
[Guid("1841C6D7-4F9D-42C0-AF41-8747538F10E5")]
internal partial interface IApplicationViewCollection
{
    [PreserveSig] int GetViews(out nint array);                              // Slot 0. Unused
    [PreserveSig] int GetViewsByZOrder(out nint array);                      // Slot 1. Unused
    [PreserveSig] int GetViewsByAppUserModelId(nint id, out nint array);     // Slot 2. Unused
    [PreserveSig] int GetViewForHwnd(nint hwnd, out nint view);              // Slot 3
}

[GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
[Guid("4CE81583-1E4C-4632-A621-07A53543148F")]
internal partial interface IVirtualDesktopPinnedApps
{
    [PreserveSig] int IsAppIdPinned(string appId, out int pinned);
    [PreserveSig] int PinAppID(string appId);
    [PreserveSig] int UnpinAppID(string appId);
    [PreserveSig] int IsViewPinned(nint view, out int pinned);               // view is IApplicationView*
    [PreserveSig] int PinView(nint view);
    [PreserveSig] int UnpinView(nint view);
}

[GeneratedComInterface]
[Guid("372E1D3B-38D3-42E4-A15B-8AB2B178F513")]
internal partial interface IApplicationView
{
    // The 3 of IInspectable and the first 11 of IApplicationView. Must not be called. Arguments differ from the actual ones.
    [PreserveSig] int ReservedGetIids();
    [PreserveSig] int ReservedGetRuntimeClassName();
    [PreserveSig] int ReservedGetTrustLevel();
    [PreserveSig] int ReservedSetFocus();
    [PreserveSig] int ReservedSwitchTo();
    [PreserveSig] int ReservedTryInvokeBack();
    [PreserveSig] int ReservedGetThumbnailWindow();
    [PreserveSig] int ReservedGetMonitor();
    [PreserveSig] int ReservedGetVisibility();
    [PreserveSig] int ReservedSetCloak();
    [PreserveSig] int ReservedGetPosition();
    [PreserveSig] int ReservedSetPosition();
    [PreserveSig] int ReservedInsertAfterWindow();
    [PreserveSig] int ReservedGetExtendedFramePosition();
    [PreserveSig] int GetAppUserModelId(out nint appId);   // 14, 0-based, after IUnknown
}

[GeneratedComInterface]
[Guid("53F5CA0B-158F-4124-900C-057158060B27")]
internal partial interface IVirtualDesktopManagerInternal
{
    [PreserveSig] int GetCount(out int count);                                   // Slot 0
    [PreserveSig] int MoveViewToDesktop(nint view, nint desktop);                // Slot 1
    [PreserveSig] int CanViewMoveDesktops(nint view, out int canMove);           // Slot 2. Unused
    [PreserveSig] int GetCurrentDesktop(out nint desktop);                       // Slot 3
    [PreserveSig] int GetDesktops(out nint desktops);                            // Slot 4
    [PreserveSig] int GetAdjacentDesktop(nint from, uint direction, out nint desktop); // Slot 5
}

[GeneratedComInterface]
[Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9")]
internal partial interface IObjectArray
{
    [PreserveSig] int GetCount(out uint count);
    [PreserveSig] int GetAt(uint index, in Guid riid, out nint obj);
}

[GeneratedComInterface]
[Guid("3F07F4BE-B107-441A-AF0F-39D82529072C")]
internal partial interface IVirtualDesktop
{
    [PreserveSig] int IsViewVisible(nint view, out int visible);   // Slot 0. Unused
    [PreserveSig] int GetId(out Guid id);                          // Slot 1
}

/// <summary>IVirtualDesktopManager of the public API. The CLSID is <see cref="VirtualDesktopShellIds.ManagerClsid"/>.</summary>
[GeneratedComInterface]
[Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B")]
internal partial interface IVirtualDesktopManager
{
    [PreserveSig] int IsWindowOnCurrentVirtualDesktop(nint hwnd, out int onCurrent);   // Unused
    [PreserveSig] int GetWindowDesktopId(nint hwnd, out Guid desktopId);
}
