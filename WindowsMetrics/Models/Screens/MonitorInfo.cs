namespace WindowsMetrics.Models.Screens;

public sealed record MonitorInfo(
    Rectangle MonitorRect,
    Rectangle WorkRect,
    bool IsPrimary,
    uint DpiX = 96,
    uint DpiY = 96,
    string DeviceName = "",
    string DevicePath = "")
{
    public int CenterX => (MonitorRect.Left + MonitorRect.Right) / 2;

    public int CenterY => (MonitorRect.Top + MonitorRect.Bottom) / 2;

    public int Width => MonitorRect.Width;

    public int Height => MonitorRect.Height;

    public string IdentityKey => DevicePath.Length > 0 ? DevicePath : DeviceName;
}
