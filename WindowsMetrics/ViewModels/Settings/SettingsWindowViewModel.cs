using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Services.Abstractions;
using WindowsMetrics.Services.Abstractions.Features;

namespace WindowsMetrics.ViewModels.Settings;

public sealed partial class SettingsWindowViewModel(
    IFeatureHost host, IUiDispatcher dispatcher, ISettingsDialogs dialogs, FontSettingsViewModel font)
    : ObservableObject, IDisposable
{
    private readonly List<ISettingsPage> _pages = [];

    public FontSettingsViewModel Font => font;

    public GeneralPageViewModel General { get; } = new(dialogs);

    public PriorityPageViewModel Priority { get; } = new(host, dialogs);

    public DesktopPinPageViewModel DesktopPins { get; } = new(host, dialogs);

    public StartupAppsPageViewModel StartupApps { get; } = new(host, dialogs);

    public HotkeysPageViewModel Hotkeys { get; } = new(dialogs);

    public ISettingsDialogs Dialogs => dialogs;

    [ObservableProperty]
    public partial bool IsKurokoRunning { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand), nameof(AcceptCommand))]
    public partial bool IsApplying { get; private set; }

    public event Action? CloseRequested;

    public void Initialize()
    {
        Font.Initialize();
        _pages.Add(General);
        _pages.Add(Priority);
        _pages.Add(DesktopPins);
        _pages.Add(StartupApps);
        _pages.Add(Hotkeys);
        Load();
        host.StatusChanged += OnStatusChanged;
        host.RequestDesktopPinProbe();
    }

    public void Dispose() => host.StatusChanged -= OnStatusChanged;

    private void Load()
    {
        FeatureSettings snapshot = host.GetSettingsSnapshot();
        foreach (ISettingsPage page in _pages)
        {
            page.Load(snapshot);
        }
        IsKurokoRunning = host.Status.IsKurokoRunning;
    }

    private bool CanApply => !IsApplying;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        IsApplying = true;
        try
        {
            Action<FeatureSettings>[] edits = [.. _pages.Select(p => p.CaptureEdit())];
            await host.ApplyAsync(settings =>
            {
                foreach (Action<FeatureSettings> edit in edits)
                {
                    edit(settings);
                }
            });
            Load();
        }
        finally
        {
            IsApplying = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task AcceptAsync()
    {
        await ApplyAsync();
        CloseRequested?.Invoke();
    }

    private void OnStatusChanged() =>
        _ = dispatcher.InvokeAsync(() =>
        {
            IsKurokoRunning = host.Status.IsKurokoRunning;
            Priority.UpdateStatus();
            DesktopPins.UpdateStatus();
            StartupApps.UpdateStatus();
        });
}
