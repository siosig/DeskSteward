namespace WindowsMetrics.Models.Ime;

public static class ImeLanguageRules
{
    // Low 16 bits of the HKL. 0x0411 = ja-JP.
    private const int LangJapanese = 0x0411;

    // Terminal processes whose IME state cannot be obtained reliably (without extension).
    private static readonly string[] TerminalProcesses =
    [
        "powershell",
        "pwsh",
        "cmd",
        "WindowsTerminal",
        "conhost",
        "wezterm-gui",
        "alacritty",
        "mintty",
    ];

    public static bool IsTerminalProcess(string processNameNoExt) =>
        TerminalProcesses.Contains(processNameNoExt, StringComparer.OrdinalIgnoreCase);

    public static LanguageType GetLanguageType(int langId) =>
        langId == LangJapanese ? LanguageType.Japanese : LanguageType.English;
}
