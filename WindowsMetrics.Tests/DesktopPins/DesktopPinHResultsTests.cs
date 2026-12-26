using WindowsMetrics.Models.DesktopPins;

namespace WindowsMetrics.Tests.DesktopPins;

public sealed class DesktopPinHResultsTests
{
    [Theory]
    [InlineData(0u, DesktopPinFailureKind.None)]
    [InlineData(1u, DesktopPinFailureKind.None)]
    [InlineData(0x800706BAu, DesktopPinFailureKind.Disconnected)]
    [InlineData(0x800706BEu, DesktopPinFailureKind.Disconnected)]
    [InlineData(0x80010108u, DesktopPinFailureKind.Disconnected)]
    [InlineData(0x80010007u, DesktopPinFailureKind.Disconnected)]
    [InlineData(0x80010012u, DesktopPinFailureKind.Disconnected)]
    [InlineData(0x800401FDu, DesktopPinFailureKind.Disconnected)]
    [InlineData(0x8002802Bu, DesktopPinFailureKind.NoView)]
    [InlineData(0x80004002u, DesktopPinFailureKind.Unsupported)]
    [InlineData(0x80004001u, DesktopPinFailureKind.Unsupported)]
    [InlineData(0x80070005u, DesktopPinFailureKind.Other)]
    [InlineData(0x80004005u, DesktopPinFailureKind.Other)]
    public void Classify_ReturnsKind(uint hr, DesktopPinFailureKind expected) => Assert.Equal(expected, DesktopPinHResults.Classify(unchecked((int)hr)));
}
