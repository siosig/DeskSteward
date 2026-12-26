using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Hotkeys;

/// <summary>The second and later internal commands and the wait times between commands. The first is held by Cmd and Args of HotkeyEntry.</summary>
public sealed class CommandSequence
{
    public const int DefaultIntervalMs = 100;
    public const int MinIntervalMs = 0;
    public const int MaxIntervalMs = 60000;

    /// <summary>Upper limit of commands that can be registered in one entry (including the first).</summary>
    public const int MaxCommands = 50;

    [JsonPropertyName("intervalMs")]
    [JsonPropertyOrder(0)]
    public int IntervalMs { get; set; } = DefaultIntervalMs;

    [JsonPropertyName("following")]
    [JsonPropertyOrder(1)]
    public List<HotkeyCommand> Following { get; set; } = [];

    /// <summary>Rounds values into their valid ranges and removes invalid elements.</summary>
    public void Clamp()
    {
        Following ??= [];
        Following.RemoveAll(command => command is null);
        if (Following.Count > MaxCommands - 1)
        {
            Following.RemoveRange(MaxCommands - 1, Following.Count - (MaxCommands - 1));
        }

        foreach (HotkeyCommand command in Following)
        {
            command.Args ??= string.Empty;
        }

        IntervalMs = Math.Clamp(IntervalMs, MinIntervalMs, MaxIntervalMs);
    }

    public CommandSequence Clone() => new()
    {
        IntervalMs = IntervalMs,
        Following = [.. Following.Select(command => command with { })],
    };
}
