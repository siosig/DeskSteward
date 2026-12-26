using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Abstractions;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Tests.Support.Features;

internal sealed class InlineUiDispatcher : IUiDispatcher
{
    public Task InvokeAsync(Action action)
    {
        action();
        return Task.CompletedTask;
    }
}

internal sealed class FakeSettingsDialogs : ISettingsDialogs
{
    public string? BrowseResult { get; set; }

    public bool ConfirmResult { get; set; }

    public List<string> Messages { get; } = [];

    public HotkeyEntry? HotkeyResult { get; set; }

    public ProcessPriorityRule? PriorityResult { get; set; }

    public DesktopPinRule? DesktopPinResult { get; set; }

    public IReadOnlyList<string> OtherNames { get; private set; } = [];

    public StartupApp? StartupAppResult { get; set; }

    public IReadOnlyList<string> OtherPaths { get; private set; } = [];

    public ProcessPriorityRule? EditPriorityRule(ProcessPriorityRule? existing, IReadOnlyList<string> processNames) =>
        PriorityResult;

    public DesktopPinRule? EditDesktopPinRule(
        DesktopPinRule? existing, IReadOnlyList<string> otherNames, IReadOnlyList<string> processNames)
    {
        OtherNames = otherNames;
        return DesktopPinResult;
    }

    public StartupApp? EditStartupApp(
        StartupApp? existing, IReadOnlyList<string> otherPaths, Func<string, Task<PlacementCapture>> capture)
    {
        OtherPaths = otherPaths;
        return StartupAppResult;
    }

    public HotkeyEntry? EditHotkey(HotkeyEntry? existing) => HotkeyResult;

    public string? BrowseFile(string filter) => BrowseResult;

    public void ShowMessage(string text) => Messages.Add(text);

    public bool Confirm(string text)
    {
        Messages.Add(text);
        return ConfirmResult;
    }
}
