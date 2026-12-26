namespace DeskSteward.Services.Abstractions;

/// <summary>Reads the current virtual desktop name. Null if unknown.</summary>
public interface IVirtualDesktopReader
{
    string? ReadCurrentName();
}
