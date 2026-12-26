using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Input;

namespace WindowsMetrics.Services.Hotkeys;

/// <summary>登録済みのホットキーを保持し、押されたキーと照合する。</summary>
public sealed class HotkeyTable
{
    private const int MaxEntries = 256;

    /// <summary>読み込んだ項目。</summary>
    public IReadOnlyList<HotkeyEntry> Entries { get; private set; } = [];

    /// <summary>先頭の 256 件で置き換える。</summary>
    public void Load(IReadOnlyList<HotkeyEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        Entries = [.. entries.Take(MaxEntries)];
    }

    /// <summary>項目をすべて捨てる。</summary>
    public void Clear() => Entries = [];

    /// <summary>仮想キーと修飾キーが完全に一致する最初の項目を返す。</summary>
    public HotkeyEntry? Find(HotkeyPress press)
    {
        foreach (HotkeyEntry entry in Entries)
        {
            // A vkey of 0 means that no key is assigned.
            if (entry.Vkey != 0 && entry.Vkey == press.VirtualKey && entry.Modifiers == press.Modifiers)
            {
                return entry;
            }
        }

        return null;
    }
}
