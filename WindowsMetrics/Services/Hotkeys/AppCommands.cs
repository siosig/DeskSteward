using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.Hotkeys;

/// <summary>本アプリの拡張コマンド（ID 200〜299）を実行する。</summary>
public sealed class AppCommands(Func<IFeatureCommands> features)
{
    /// <summary>拡張コマンドの ID の範囲（200〜299）か。</summary>
    public static bool IsAppCommandId(int id) => id is >= 200 and <= 299;

    /// <summary>拡張コマンドを実行する。成功は null。</summary>
    public CommandError? Execute(int id, string args)
    {
        if (!IsAppCommandId(id))
        {
            FeatureLog.Command.Warning("AppCommands: ID out of range: {Id}", id);
            return CommandError.InvalidCommand;
        }

        if (id is not (200 or 201 or 202 or 203 or 210 or 211 or 212 or 220 or 221 or 222))
        {
            FeatureLog.Command.Warning("AppCommands: unsupported ID: {Id}", id);
            return CommandError.PlatformNotSupported;
        }

        if (id is 220 or 221 && string.IsNullOrEmpty(args))
        {
            FeatureLog.Command.Warning("AppCommands: id={Id} requires a process name", id);
            return CommandError.ApiCallFailed;
        }

        // Resolved on each call because the implementation depends on this class (cycle).
        IFeatureCommands target = features();
        switch (id)
        {
            case 200: target.ToggleIndicatorVisible(); break;
            case 201: target.TogglePixelDetection(); break;
            case 202: target.ReloadSettings(); break;
            case 203: target.ToggleBackgroundImageVisible(); break;
            case 210: target.TogglePowerModeAndNotify(); break;
            case 211: target.ApplyHighPerformancePower(); break;
            case 212: target.RestorePowerBackup(); break;
            case 220: target.SetRuleEnabled(args, false); break;
            case 221: target.SetRuleEnabled(args, true); break;
            case 222: target.PauseAllRules(); break;
        }

        return null;
    }
}
