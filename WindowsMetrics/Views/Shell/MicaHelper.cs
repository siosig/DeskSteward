using System.Windows;
using System.Windows.Interop;

namespace WindowsMetrics.Views.Shell;

public static class MicaHelper
{
    private enum DWMWINDOWATTRIBUTE
    {
        DWMWA_USE_IMMERSIVE_DARK_MODE = 20,
        DWMWA_SYSTEMBACKDROP_TYPE = 38,
    }

    private enum DWM_SYSTEMBACKDROP_TYPE
    {
        DWMSBT_AUTO = 0,
        DWMSBT_NONE = 1,
        DWMSBT_MAINWINDOW = 2, // Mica
        DWMSBT_TRANSIENTWINDOW = 3, // Acrylic
        DWMSBT_TABBEDWINDOW = 4, // Mica Alt
    }

    public static void Apply(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        // Enable dark mode
        int dark = 1;
        NativeMethods.DwmSetWindowAttribute(hwnd, (int)DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, in dark, sizeof(int));

        // Apply Mica backdrop
        int mica = (int)DWM_SYSTEMBACKDROP_TYPE.DWMSBT_MAINWINDOW;
        NativeMethods.DwmSetWindowAttribute(hwnd, (int)DWMWINDOWATTRIBUTE.DWMWA_SYSTEMBACKDROP_TYPE, in mica, sizeof(int));
    }
}
