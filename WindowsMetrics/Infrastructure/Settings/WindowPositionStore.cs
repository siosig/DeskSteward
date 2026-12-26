using Microsoft.Win32;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.Infrastructure.Settings;

public sealed class WindowPositionStore(string regPath = AppSettings.DefaultRegPath) : IWindowPositionStore
{
    public WindowPosition? Load()
    {
        using var key = Registry.CurrentUser.OpenSubKey(regPath);
        if (key == null) return null;
        if (key.GetValue("Left") is int l && key.GetValue("Top") is int t)
        {
            double w = key.GetValue("Width") is int wi ? wi : 300;
            return new WindowPosition(l, t, w);
        }
        return null;
    }

    public void Save(WindowPosition position)
    {
        using var key = Registry.CurrentUser.CreateSubKey(regPath);
        key.SetValue("Left", (int)position.Left, RegistryValueKind.DWord);
        key.SetValue("Top", (int)position.Top, RegistryValueKind.DWord);
        key.SetValue("Width", (int)position.Width, RegistryValueKind.DWord);
    }
}
