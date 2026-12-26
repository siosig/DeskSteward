using WindowsMetrics.Services.Abstractions;
using WindowsMetrics.Tests.Support.Features;
using WindowsMetrics.ViewModels;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Tests.ViewModels;

public sealed class SettingsWindowViewModelTests
{
    private readonly FakeFeatureHost _host = new();

    private SettingsWindowViewModel Create()
    {
        var viewModel = new SettingsWindowViewModel(
            _host, new InlineUiDispatcher(), new FakeSettingsDialogs(), new FontSettingsViewModel(new NullSettings(), new NullFonts()));
        viewModel.Initialize();
        return viewModel;
    }

    [Fact]
    public async Task Apply_CallsTheHostOnce()
    {
        using SettingsWindowViewModel viewModel = Create();

        await viewModel.ApplyCommand.ExecuteAsync(null);

        Assert.Equal(1, _host.ApplyCount);
    }

    [Fact]
    public async Task Accept_AppliesAndRequestsClose()
    {
        using SettingsWindowViewModel viewModel = Create();
        int closeRequests = 0;
        viewModel.CloseRequested += () => closeRequests++;

        await viewModel.AcceptCommand.ExecuteAsync(null);

        Assert.Equal(1, _host.ApplyCount);
        Assert.Equal(1, closeRequests);
    }

    [Fact]
    public void Initialize_DoesNotApply()
    {
        using SettingsWindowViewModel viewModel = Create();

        Assert.Equal(0, _host.ApplyCount);
    }

    [Fact]
    public void StatusChanged_UpdatesTheWarning()
    {
        using SettingsWindowViewModel viewModel = Create();

        _host.SetKurokoRunning(true);

        Assert.True(viewModel.IsKurokoRunning);
    }

    [Fact]
    public void Dispose_Unsubscribes()
    {
        SettingsWindowViewModel viewModel = Create();

        viewModel.Dispose();

        Assert.False(_host.HasStatusSubscribers);
    }

    private sealed class NullSettings : IUserSettings
    {
        public string FontFamilyName { get; set; } = "Consolas";

        public double FontSize { get; set; } = 12;

        public bool IsCalendarExpanded { get; set; }

        public void Save()
        {
        }
    }

    private sealed class NullFonts : IAppFontService
    {
        public IReadOnlyList<string> GetInstalledFamilies() => ["Consolas"];

        public void Apply(string family, double size)
        {
        }
    }
}
