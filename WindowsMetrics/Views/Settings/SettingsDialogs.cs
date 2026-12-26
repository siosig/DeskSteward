using System.Windows;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.ViewModels.Settings;
// Both WPF and WinForms are referenced.
using MessageBox = System.Windows.MessageBox;

namespace WindowsMetrics.Views.Settings;

public sealed class SettingsDialogs : ISettingsDialogs
{
    public ProcessPriorityRule? EditPriorityRule(ProcessPriorityRule? existing, IReadOnlyList<string> processNames)
    {
        var viewModel = new PriorityRuleEditViewModel(existing, processNames);
        var dialog = new PriorityRuleDialog(viewModel) { Owner = ActiveWindow() };
        return dialog.ShowDialog() == true ? viewModel.Result : null;
    }

    public DesktopPinRule? EditDesktopPinRule(
        DesktopPinRule? existing, IReadOnlyList<string> otherNames, IReadOnlyList<string> processNames)
    {
        var viewModel = new DesktopPinRuleEditViewModel(existing, otherNames, processNames);
        var dialog = new DesktopPinRuleDialog(viewModel) { Owner = ActiveWindow() };
        return dialog.ShowDialog() == true ? viewModel.Result : null;
    }

    public StartupApp? EditStartupApp(
        StartupApp? existing, IReadOnlyList<string> otherPaths, Func<string, Task<PlacementCapture>> capture)
    {
        var viewModel = new StartupAppEditViewModel(existing, otherPaths, capture, this);
        var dialog = new StartupAppDialog(viewModel) { Owner = ActiveWindow() };
        return dialog.ShowDialog() == true ? viewModel.Result : null;
    }

    public HotkeyEntry? EditHotkey(HotkeyEntry? existing)
    {
        var viewModel = new HotkeyEditViewModel(existing, this);
        var dialog = new HotkeyDialog(viewModel) { Owner = ActiveWindow() };
        return dialog.ShowDialog() == true ? viewModel.Result : null;
    }

    // The WinForms dialog: the WPF one lives in a namespace this layer must not use.
    public string? BrowseFile(string filter)
    {
        using var dialog = new System.Windows.Forms.OpenFileDialog { Filter = filter };
        return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.FileName : null;
    }

    public void ShowMessage(string text) =>
        MessageBox.Show(ActiveWindow(), text, UiStrings.Settings_Title);

    public bool Confirm(string text) =>
        MessageBox.Show(ActiveWindow(), text, UiStrings.Settings_Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes;

    private static Window ActiveWindow() =>
        System.Windows.Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
        ?? System.Windows.Application.Current.MainWindow;
}
