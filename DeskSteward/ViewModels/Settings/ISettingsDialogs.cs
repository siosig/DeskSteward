using DeskSteward.Models.DesktopPins;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Models.Priority;
using DeskSteward.Models.StartupApps;

namespace DeskSteward.ViewModels.Settings;

public interface ISettingsDialogs
{
    ProcessPriorityRule? EditPriorityRule(ProcessPriorityRule? existing, IReadOnlyList<string> processNames);

    DesktopPinRule? EditDesktopPinRule(
        DesktopPinRule? existing, IReadOnlyList<string> otherNames, IReadOnlyList<string> processNames);

    StartupApp? EditStartupApp(
        StartupApp? existing, IReadOnlyList<string> otherPaths, Func<string, Task<PlacementCapture>> capture);

    HotkeyEntry? EditHotkey(HotkeyEntry? existing);

    string? BrowseFile(string filter);

    void ShowMessage(string text);

    bool Confirm(string text);
}
