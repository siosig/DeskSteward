using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace WindowsMetrics.Models.Hotkeys;

/// <summary>Persisted model of one hotkey entry. JSON keys and their order must not change.</summary>
public sealed class HotkeyEntry
{
    /// <summary>Display comment. If empty, the file name part of Exe is used instead. 0-256 characters.</summary>
    [JsonPropertyName("note")]
    [JsonPropertyOrder(0)]
    public string Note { get; set; } = string.Empty;

    /// <summary>Index in the icon list. Valid range [0, 99].</summary>
    [JsonPropertyName("icon")]
    [JsonPropertyOrder(1)]
    public int Icon { get; set; } = 0;

    /// <summary>Category number. Valid range [0, 39]. 0-11 are fixed categories, 12-39 are user-defined.</summary>
    [JsonPropertyName("category")]
    [JsonPropertyOrder(2)]
    public int Category { get; set; } = 0;

    /// <summary>Executable file path / URL / document / folder. Empty when Cmd &gt;= 0. 0-1024 characters.</summary>
    [JsonPropertyName("exe")]
    [JsonPropertyOrder(3)]
    public string Exe { get; set; } = string.Empty;

    /// <summary>Command line arguments. 0-65535 characters.</summary>
    [JsonPropertyName("args")]
    [JsonPropertyOrder(4)]
    public string Args { get; set; } = string.Empty;

    /// <summary>Working directory. 0-1024 characters.</summary>
    [JsonPropertyName("dir")]
    [JsonPropertyOrder(5)]
    public string Dir { get; set; } = string.Empty;

    /// <summary>Path of the WAV file played on execution. 0-1024 characters.</summary>
    [JsonPropertyName("sound")]
    [JsonPropertyOrder(6)]
    public string Sound { get; set; } = string.Empty;

    /// <summary>
    /// Modifier key bitmask. OR of MOD_ALT(1) / MOD_CONTROL(2) / MOD_SHIFT(4) / MOD_WIN(8).
    /// </summary>
    [JsonPropertyName("modifiers")]
    [JsonPropertyOrder(7)]
    public int Modifiers { get; set; } = 0;

    /// <summary>
    /// Virtual key code. Valid range [0, 1023].
    /// 512=vkMouse / 513=vkDelete / 514=vkLirc (unused) / 515=vkJoy (unused).
    /// </summary>
    [JsonPropertyName("vkey")]
    [JsonPropertyOrder(8)]
    public int Vkey { get; set; } = 0;

    /// <summary>
    /// Scan code, or mouse wheel identifier (scanWheelUp = 0x40000000, etc.).
    /// </summary>
    [JsonPropertyName("scanCode")]
    [JsonPropertyOrder(9)]
    public int ScanCode { get; set; } = 0;

    /// <summary>
    /// Internal command ID. Default -1 (not a command). Valid values are -1, [0, 120], or [200, 299].
    /// Valid only when Exe is empty.
    /// </summary>
    [JsonPropertyName("cmd")]
    [JsonPropertyOrder(10)]
    public int Cmd { get; set; } = -1;

    /// <summary>Window show state. 0=Normal, 1=Maximized, 2=Minimized.</summary>
    [JsonPropertyName("cmdShow")]
    [JsonPropertyOrder(11)]
    public int CmdShow { get; set; } = 0;

    /// <summary>Opacity of the launched app. 0=not set, 1-255=set value. Valid range [0, 255].</summary>
    [JsonPropertyName("opacity")]
    [JsonPropertyOrder(12)]
    public int Opacity { get; set; } = 0;

    /// <summary>
    /// Process priority. 0=Idle, 1=Normal, 2=High, 3=Realtime, 4=BelowNormal, 5=AboveNormal.
    /// Valid range [0, 5]. Default 1 (Normal).
    /// </summary>
    [JsonPropertyName("priority")]
    [JsonPropertyOrder(13)]
    public int Priority { get; set; } = 1;

    /// <summary>Disables the hotkey. If true, it stays in the list but does not respond.</summary>
    [JsonPropertyName("disable")]
    [JsonPropertyOrder(14)]
    public bool Disable { get; set; } = false;

    /// <summary>Allows multiple instances. If false, brings it to the front when already running.</summary>
    [JsonPropertyName("multInst")]
    [JsonPropertyOrder(15)]
    public bool MultInst { get; set; } = false;

    /// <summary>Whether to show it in the system tray menu.</summary>
    [JsonPropertyName("trayMenu")]
    [JsonPropertyOrder(16)]
    public bool TrayMenu { get; set; } = false;

    /// <summary>Whether to run it automatically when the app starts.</summary>
    [JsonPropertyName("autoStart")]
    [JsonPropertyOrder(17)]
    public bool AutoStart { get; set; } = false;

    /// <summary>Whether to show a confirmation dialog before execution.</summary>
    [JsonPropertyName("ask")]
    [JsonPropertyOrder(18)]
    public bool Ask { get; set; } = false;

    /// <summary>Whether to show a countdown before execution (the user can cancel).</summary>
    [JsonPropertyName("delay")]
    [JsonPropertyOrder(19)]
    public bool Delay { get; set; } = false;

    /// <summary>Whether to run with administrator rights (shows a UAC prompt).</summary>
    [JsonPropertyName("admin")]
    [JsonPropertyOrder(20)]
    public bool Admin { get; set; } = false;

    /// <summary>
    /// Always false: the key is kept only so that saved settings keep their format.
    /// Left/right distinction uses <see cref="HotkeyGlobalOptions.DistinguishLeftRightModifiers"/>.
    /// </summary>
    [JsonPropertyName("distinguishLR")]
    [JsonPropertyOrder(21)]
    [SuppressMessage("Performance", "CA1822", Justification = "Kept as an instance property to preserve the JSON key")]
    public bool DistinguishLR
    {
        get => false;
        set { /* For compatibility. This key is not used, so the read value is discarded. */ }
    }

    /// <summary>The second and later internal commands and intervals. null when there is one command, or for app launch.</summary>
    [JsonPropertyName("sequence")]
    [JsonPropertyOrder(22)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CommandSequence? Sequence { get; set; }

    /// <summary>Returns copies of all commands including the first, in execution order.</summary>
    public IReadOnlyList<HotkeyCommand> GetCommands()
    {
        List<HotkeyCommand> commands = [new HotkeyCommand { Cmd = Cmd, Args = Args }];
        if (Sequence is not null)
        {
            commands.AddRange(Sequence.Following.Select(command => command with { }));
        }

        return commands;
    }

    /// <summary>Sets all commands and the interval (milliseconds). If there is only one, <see cref="Sequence"/> is set to null.</summary>
    public void SetCommands(IReadOnlyList<HotkeyCommand> commands, int intervalMs)
    {
        ArgumentNullException.ThrowIfNull(commands);
        if (commands.Count == 0)
        {
            throw new ArgumentException("commands must not be empty", nameof(commands));
        }

        Cmd = commands[0].Cmd;
        Args = commands[0].Args;
        Sequence = commands.Count == 1
            ? null
            : new CommandSequence
            {
                IntervalMs = intervalMs,
                Following = [.. commands.Skip(1).Select(command => command with { })],
            };
    }

    /// <summary><see cref="Note"/>, or <see cref="Exe"/> when the note is empty.</summary>
    [JsonIgnore]
    public string DisplayName => Note.Length == 0 ? Exe : Note;

    public HotkeyEntry Clone() => new()
    {
        Note = Note,
        Icon = Icon,
        Category = Category,
        Exe = Exe,
        Args = Args,
        Dir = Dir,
        Sound = Sound,
        Modifiers = Modifiers,
        Vkey = Vkey,
        ScanCode = ScanCode,
        Cmd = Cmd,
        CmdShow = CmdShow,
        Opacity = Opacity,
        Priority = Priority,
        Disable = Disable,
        MultInst = MultInst,
        TrayMenu = TrayMenu,
        AutoStart = AutoStart,
        Ask = Ask,
        Delay = Delay,
        Admin = Admin,
        Sequence = Sequence?.Clone(),
    };
}
