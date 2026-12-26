using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Hotkeys;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Hotkeys.Services;

/// <summary>Checks the call target and arguments of each internal command ID, for all IDs (0-120, 200-299).</summary>
public sealed class CommandRoutingTests
{
    private const string Param = "p";

    private static readonly Dictionary<int, string> Routes = BuildRoutes();

    private static Dictionary<int, string> BuildRoutes()
    {
        Dictionary<int, string> routes = [];
        void Add(string call, params int[] ids)
        {
            foreach (int id in ids)
            {
                routes.Add(id, call);
            }
        }

        Add($"Media.EjectCD({Param})", 0, 100);
        Add($"Media.CloseCD({Param})", 1);
        Add("Media.PlayPauseCd()", 39);
        Add("Media.NextTrack()", 40);
        Add("Media.Stop()", 41);
        Add("Media.PrevTrack()", 42);
        Add("Media.PlayPause()", 120);
        Add("Power.Shutdown()", 2, 38);
        Add("Power.Restart()", 3);
        Add("Power.Sleep()", 4);
        Add("Power.LogOff()", 5);
        Add("Power.TurnOffMonitor()", 19);
        Add("Power.LockWorkstation()", 63);
        Add("Power.Hibernate()", 64);
        Add("Window.Maximize()", 7);
        Add("Window.Minimize()", 8, 101);
        Add("Window.Close()", 9);
        Add("Window.ToggleAlwaysOnTop()", 10, 25);
        Add("Window.Center()", 28, 90);
        Add("Window.SetOpacity(128)", 77);
        Add("Window.ShowDesktop()", 81);
        Add("Window.SwitchToNext()", 83, 84);
        Add("Window.AdjustOpacity(10)", 110);
        Add("Window.AdjustOpacity(-10)", 111);
        Add("Window.MaximizeAll()", 112);
        for (int id = 29; id <= 36; id++)
        {
            Add($"Window.Snap({ScreenEdgeLayout.FromCommandId(id)})", id);
        }

        Add("Process.Kill()", 11);
        Add($"Process.Launch({Param}|||False|0)", 20, 60);
        Add($"Process.Launch({Param}|||True|0)", 59);
        Add("Process.SetPriority(Idle)", 46);
        Add("Process.SetPriority(Normal)", 47);
        Add("Process.SetPriority(High)", 48);
        Add("Process.SetPriority(RealTime)", 49);
        Add("Volume.Adjust(0.05)", 13, 15);
        Add("Volume.Adjust(-0.05)", 14, 16);
        Add("Volume.ToggleMute()", 17, 58);
        Add($"Volume.Execute({Param})", 78);
        Add("Display.Rotate(90)", 18);
        Add("Display.Rotate(180)", 23);
        Add($"Text.ExecuteMacro({Param})", 26, 27, 74);
        Add($"Text.PasteText({Param})", 67);
        Add($"Text.SetClipboardText({Param})", 94);
        foreach (int id in (int[])[37, 43, 44, 45, 75, 76, 79, 80, 108])
        {
            Add($"Mouse.Execute({id})", id);
        }

        foreach (int id in (int[])[
            6, 12, 22, 24, 50, 51, 52, 53, 54, 55, 56, 57, 61, 66, 70, 85, 86, 87, 88, 89, 91,
            95, 96, 97, 98, 99, 103, 104, 105, 106, 107, 109, 113, 114])
        {
            Add($"System.Execute({id},{Param})", id);
        }

        Add("VirtualDesktop.SwitchNext()", 116);
        Add("VirtualDesktop.SwitchPrevious()", 117);
        Add("VirtualDesktop.CreateNew()", 118);
        Add("VirtualDesktop.CloseCurrent()", 119);
        for (int id = 230; id <= 235; id++)
        {
            Add($"WindowShortcut.Execute({id})", id);
        }

        for (int id = 236; id <= 239; id++)
        {
            Add($"VirtualDesktop.Move({id})", id);
        }

        Add("App.ToggleIndicatorVisible()", 200);
        Add("App.TogglePixelDetection()", 201);
        Add("App.ReloadSettings()", 202);
        Add("App.ToggleBackgroundImageVisible()", 203);
        Add("App.TogglePowerModeAndNotify()", 210);
        Add("App.ApplyHighPerformancePower()", 211);
        Add("App.RestorePowerBackup()", 212);
        Add($"App.SetRuleEnabled({Param},False)", 220);
        Add($"App.SetRuleEnabled({Param},True)", 221);
        Add("App.PauseAllRules()", 222);
        return routes;
    }

    public static TheoryData<int> AllIds() => [.. Enumerable.Range(0, 121).Concat(Enumerable.Range(200, 100))];

    [Theory]
    [MemberData(nameof(AllIds))]
    public void Execute_RoutesEachIdAsTabled(int id)
    {
        List<string> log = [];
        var recorder = new HotkeyRecordingCommands(log);
        var executor = new CommandExecutor(recorder.ToCommandSet(), new AppCommands(() => recorder));

        CommandError? result = executor.Execute(id, Param);

        if (Routes.TryGetValue(id, out string? expected))
        {
            Assert.Null(result);
            Assert.Equal([expected], log);
        }
        else if (id is 65 or 102 or 115)
        {
            Assert.Null(result);
            Assert.Empty(log);
        }
        else
        {
            Assert.Equal(id >= 200 ? CommandError.PlatformNotSupported : CommandError.InvalidCommand, result);
            Assert.Empty(log);
        }
    }
}
