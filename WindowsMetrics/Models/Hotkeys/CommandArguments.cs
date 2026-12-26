using System.Diagnostics;
using System.Globalization;

namespace WindowsMetrics.Models.Hotkeys;

/// <summary>内部コマンドの ID と引数から、実行に使う値を求める。</summary>
public static class CommandArguments
{
    /// <summary>仮想デスクトップの移動方向（左）。</summary>
    public const uint DirectionLeft = 3;

    /// <summary>仮想デスクトップの移動方向（右）。</summary>
    public const uint DirectionRight = 4;

    // 透明度を下げる操作の下限。これより下げるとウィンドウを見つけられなくなる。
    private const byte MinSteppedAlpha = 25;

    /// <summary>コマンド ID 46〜49 の優先度クラスを返す。</summary>
    /// <exception cref="ArgumentOutOfRangeException">46〜49 以外の ID。</exception>
    public static ProcessPriorityClass PriorityClassFor(int commandId) => commandId switch
    {
        46 => ProcessPriorityClass.Idle,
        47 => ProcessPriorityClass.Normal,
        48 => ProcessPriorityClass.High,
        49 => ProcessPriorityClass.RealTime,
        _ => throw new ArgumentOutOfRangeException(nameof(commandId)),
    };

    /// <summary>コマンド ID 236〜239 の移動方向と、移動後に切り替えるかを返す。</summary>
    /// <exception cref="ArgumentOutOfRangeException">236〜239 以外の ID。</exception>
    public static (uint Direction, bool Follow) WindowMoveFor(int commandId) => commandId switch
    {
        236 => (DirectionRight, false),
        237 => (DirectionLeft, false),
        238 => (DirectionRight, true),
        239 => (DirectionLeft, true),
        _ => throw new ArgumentOutOfRangeException(nameof(commandId)),
    };

    /// <summary>現在のアルファに増分を足す。下げるときは下限（現在値が下限未満なら現在値）で止める。</summary>
    public static byte NextAlpha(byte current, int delta)
    {
        int min = Math.Min(current, MinSteppedAlpha);
        return (byte)Math.Clamp(current + delta, min, 255);
    }

    /// <summary>先頭の符号付き整数を読み、残りは無視する。数字が無いか int を超えれば false。</summary>
    public static bool TryReadLeadingInt(ReadOnlySpan<char> text, out int value)
    {
        int i = 0;
        if (i < text.Length && text[i] is '+' or '-')
        {
            i++;
        }

        int digitsStart = i;
        while (i < text.Length && char.IsAsciiDigit(text[i]))
        {
            i++;
        }

        if (i == digitsStart)
        {
            value = 0;
            return false;
        }

        return int.TryParse(text[..i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>仮想デスクトップの操作に対応する OS（ビルド 22000 以降）かを返す。</summary>
    // Windows 10 と 11 はどちらも Major=10・Minor=0 で、ビルド番号だけが違う。
    public static bool IsWindows11OrLater(Version osVersion)
    {
        ArgumentNullException.ThrowIfNull(osVersion);
        return osVersion.Major >= 10 && osVersion.Build >= 22000;
    }
}
