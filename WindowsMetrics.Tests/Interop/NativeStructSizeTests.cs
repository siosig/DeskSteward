using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;

namespace WindowsMetrics.Tests.Interop;

public class NativeStructSizeTests
{
    [Fact]
    public void MonitorInfoEx_HasWin32Size() => Assert.Equal(104, Marshal.SizeOf<MONITORINFOEXW>());

    [Fact]
    public void DisplayDevice_HasWin32Size() => Assert.Equal(840, Marshal.SizeOf<DISPLAY_DEVICEW>());

    [Fact]
    public void DevMode_HasWin32Size() => Assert.Equal(220, Marshal.SizeOf<DEVMODEW>());

    [Fact]
    public void BitmapInfoHeader_HasWin32Size() => Assert.Equal(40, Marshal.SizeOf<BITMAPINFOHEADER>());

    [Fact]
    public void FixedChar32_ToString_StopsAtFirstNul()
    {
        var buffer = new FixedChar32();
        buffer[0] = 'A';
        buffer[1] = 'B';
        buffer[3] = 'C';

        Assert.Equal("AB", buffer.ToString());
    }
}
