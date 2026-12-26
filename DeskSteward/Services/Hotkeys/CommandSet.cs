using DeskSteward.Services.Abstractions.Hotkeys;

namespace DeskSteward.Services.Hotkeys;

/// <summary>The set of targets that <see cref="CommandExecutor"/> dispatches to.</summary>
public sealed record CommandSet
{
    public required IVolumeCommands Volume { get; init; }

    public required IPowerCommands Power { get; init; }

    public required IWindowCommands Window { get; init; }

    public required IMouseCommands Mouse { get; init; }

    public required IMediaCommands Media { get; init; }

    public required ITextCommands Text { get; init; }

    public required IProcessCommands Process { get; init; }

    public required IDisplayCommands Display { get; init; }

    public required ISystemCommands System { get; init; }

    public required IVirtualDesktopCommands VirtualDesktop { get; init; }

    public required IWindowShortcutCommands WindowShortcut { get; init; }
}
