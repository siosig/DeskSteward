using System.ComponentModel;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32;

namespace DeskSteward.DependencySetup;

internal sealed class ServiceManager : IServiceManager
{
    private const int ErrorServiceDoesNotExist = 1060;
    private static readonly TimeSpan TransitionTimeout = TimeSpan.FromSeconds(30);

    public bool Exists(string name)
    {
        using var service = new ServiceController(name);
        try
        {
            _ = service.Status;
            return true;
        }
        catch (InvalidOperationException e)
            when (e.InnerException is Win32Exception { NativeErrorCode: ErrorServiceDoesNotExist })
        {
            return false;
        }
    }

    public string GetImagePath(string name)
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{name}");
        return key?.GetValue("ImagePath") as string
            ?? throw new InvalidOperationException($"The service '{name}' has no ImagePath.");
    }

    public bool IsAutomatic(string name)
    {
        using var service = new ServiceController(name);
        return service.StartType == ServiceStartMode.Automatic;
    }

    public bool IsRunning(string name)
    {
        using var service = new ServiceController(name);
        return service.Status == ServiceControllerStatus.Running;
    }

    public void SetImagePath(string name, string imagePath) =>
        ChangeConfig(name, NativeMethods.ServiceNoChange, imagePath);

    public void SetAutomatic(string name) =>
        ChangeConfig(name, NativeMethods.ServiceAutoStart, imagePath: null);

    public void Restart(string name)
    {
        using var service = new ServiceController(name);

        // A pending service rejects control requests, so let the transition finish first.
        if (service.Status == ServiceControllerStatus.StartPending)
        {
            service.WaitForStatus(ServiceControllerStatus.Running, TransitionTimeout);
        }

        if (service.Status is not (ServiceControllerStatus.Stopped or ServiceControllerStatus.StopPending))
        {
            service.Stop();
        }

        service.WaitForStatus(ServiceControllerStatus.Stopped, TransitionTimeout);
        service.Start();
        service.WaitForStatus(ServiceControllerStatus.Running, TransitionTimeout);
    }

    private static void ChangeConfig(string name, uint startType, string? imagePath)
    {
        using var service = new ServiceController(name);
        if (!NativeMethods.ChangeServiceConfigW(
            service.ServiceHandle,
            NativeMethods.ServiceNoChange,
            startType,
            NativeMethods.ServiceNoChange,
            imagePath,
            loadOrderGroup: null,
            tagId: 0,
            dependencies: null,
            serviceStartName: null,
            password: null,
            displayName: null))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }
}
