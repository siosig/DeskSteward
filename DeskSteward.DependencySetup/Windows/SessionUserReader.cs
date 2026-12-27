using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

namespace DeskSteward.DependencySetup;

internal static class SessionUserReader
{
    private const string ProfileListKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList";

    public static SessionUser Read()
    {
        var account = new NTAccount(
            QuerySession(NativeMethods.WtsDomainName),
            QuerySession(NativeMethods.WtsUserName));
        var sid = (SecurityIdentifier)account.Translate(typeof(SecurityIdentifier));

        using var process = WindowsIdentity.GetCurrent();
        var taskAccount = sid == process.User ? TaskAccount.InteractiveUser : TaskAccount.LocalSystem;

        return new SessionUser(sid.Value, account.Value, ReadProfilePath(sid.Value), taskAccount);
    }

    private static string QuerySession(int infoClass)
    {
        if (!NativeMethods.WTSQuerySessionInformationW(
            0, NativeMethods.CurrentSession, infoClass, out nint buffer, out _))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            return Marshal.PtrToStringUni(buffer) ?? string.Empty;
        }
        finally
        {
            NativeMethods.WTSFreeMemory(buffer);
        }
    }

    private static string ReadProfilePath(string sid)
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"{ProfileListKey}\{sid}");
        return key?.GetValue("ProfileImagePath") as string
            ?? throw new InvalidOperationException($"No profile folder is registered for {sid}.");
    }
}
