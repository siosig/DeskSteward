using System.Runtime.InteropServices;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;

namespace DeskSteward.Infrastructure.Hotkeys;

/// <summary>Power operations such as shutdown, restart, and sleep.</summary>
public sealed class PowerCommands : IPowerCommands
{
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-exitwindowsex
    private const uint EwxLogoff = 0x00000000;
    private const uint EwxShutdown = 0x00000001;
    private const uint EwxReboot = 0x00000002;
    private const uint EwxForce = 0x00000004;
    private const uint ShtdnReasonMajorOther = 0x00000000;

    // https://learn.microsoft.com/windows/win32/menurc/wm-syscommand
    private const uint WmSysCommand = 0x0112;
    private const nuint ScMonitorPower = 0xF170;
    private const nint HwndBroadcast = 0xffff;
    private const nint MonitorPowerOff = 2;

    private const string ShutdownPrivilegeName = "SeShutdownPrivilege";
    private const uint TokenAdjustPrivileges = 0x0020;
    private const uint TokenQuery = 0x0008;
    private const uint SePrivilegeEnabled = 0x00000002;

    // Pseudo handle returned by GetCurrentProcess(). CloseHandle is not needed.
    private const nint CurrentProcessPseudoHandle = -1;

    public CommandError? Shutdown() => ExitWithPrivilege(EwxShutdown);

    public CommandError? Restart() => ExitWithPrivilege(EwxReboot);

    public CommandError? Sleep() =>
        NativeMethods.SetSuspendState(false, false, false) ? null : CommandError.ApiCallFailed;

    public CommandError? LogOff() =>
        NativeMethods.ExitWindowsEx(EwxLogoff | EwxForce, ShtdnReasonMajorOther) ? null : CommandError.ApiCallFailed;

    // Broadcast results cannot be aggregated, so always report success.
    public CommandError? TurnOffMonitor()
    {
        NativeMethods.SendMessageW(HwndBroadcast, WmSysCommand, ScMonitorPower, MonitorPowerOff);
        return null;
    }

    public CommandError? LockWorkstation() =>
        NativeMethods.LockWorkStation() ? null : CommandError.ApiCallFailed;

    public CommandError? Hibernate() =>
        NativeMethods.SetSuspendState(true, false, false) ? null : CommandError.ApiCallFailed;

    private static CommandError? ExitWithPrivilege(uint flag)
    {
        if (!TryEnableShutdownPrivilege())
        {
            return CommandError.AccessDenied;
        }

        return NativeMethods.ExitWindowsEx(flag | EwxForce, ShtdnReasonMajorOther) ? null : CommandError.ApiCallFailed;
    }

    private static bool TryEnableShutdownPrivilege()
    {
        if (!NativeMethods.OpenProcessToken(
                CurrentProcessPseudoHandle, TokenAdjustPrivileges | TokenQuery, out nint token))
        {
            return false;
        }

        try
        {
            if (!NativeMethods.LookupPrivilegeValueW(null, ShutdownPrivilegeName, out LUID luid))
            {
                return false;
            }

            TOKEN_PRIVILEGES privileges = new() { PrivilegeCount = 1, Luid = luid, Attributes = SePrivilegeEnabled };

            // TRUE can be returned even when the privilege was not granted, so also check the error code right after.
            // https://learn.microsoft.com/windows/win32/api/securitybaseapi/nf-securitybaseapi-adjusttokenprivileges
            bool adjusted = NativeMethods.AdjustTokenPrivileges(token, false, ref privileges, 0, 0, 0);
            return adjusted && Marshal.GetLastPInvokeError() == 0;
        }
        finally
        {
            NativeMethods.CloseHandle(token);
        }
    }
}
