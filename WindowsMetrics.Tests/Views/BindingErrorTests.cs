using System.Diagnostics;
using System.Globalization;
using System.Windows;
using WindowsMetrics.Tests.Support;
using WindowsMetrics.Views.Sections;

namespace WindowsMetrics.Tests.Views;

[Collection(WpfCollection.Name)]
public sealed class BindingErrorTests(WpfFixture wpf)
{
    private sealed class CollectingListener : TraceListener
    {
        public List<string> Messages { get; } = [];

        public override void Write(string? message) { }

        public override void WriteLine(string? message) { }

        public override void TraceEvent(
            TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? message) =>
            Messages.Add(message ?? string.Empty);

        public override void TraceEvent(
            TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? format, params object?[]? args) =>
            Messages.Add(args is null ? format ?? string.Empty : string.Format(CultureInfo.InvariantCulture, format ?? string.Empty, args));
    }

    private async Task<List<string>> CollectBindingErrorsAsync(Func<Task> steps)
    {
        var listener = new CollectingListener();
        var source = PresentationTraceSources.DataBindingSource;
        var previousLevel = await wpf.RunAsync(() =>
        {
            PresentationTraceSources.Refresh();
            var level = source.Switch.Level;
            source.Switch.Level = SourceLevels.Warning;
            source.Listeners.Add(listener);
            return level;
        });
        try
        {
            await steps();
        }
        finally
        {
            await wpf.RunAsync(() =>
            {
                source.Listeners.Remove(listener);
                return source.Switch.Level = previousLevel;
            });
        }

        return listener.Messages;
    }

    [Fact]
    public async Task Sections_BoundToViewModel_ReportNoBindingErrors()
    {
        using var host = new SectionTestHost(wpf);
        await host.ApplyAsync(SampleSnapshots.Full());

        var errors = await CollectBindingErrorsAsync(() => wpf.RunAsync(() =>
        {
            host.Build<MemorySection>();
            host.Build<ProcessMemorySection>();
            host.Build<CpuSection>();
            host.Build<GpuSection>();
            host.Build<TemperatureSection>();
            host.Build<DiskSection>();
            host.Build<NetworkTotalSection>();
            return host.Build<NetworkProcessSection>();
        }));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task MainWindow_BoundToViewModel_ReportsNoBindingErrors()
    {
        using var host = new SectionTestHost(wpf);
        string[] texts = [];

        var errors = await CollectBindingErrorsAsync(async () =>
        {
            var window = await wpf.RunAsync(host.BuildMainWindow);
            await host.ApplyAsync(SampleSnapshots.Full());
            texts = await wpf.RunAsync(() =>
            {
                var content = (FrameworkElement)window.Content;
                SectionTestHost.Layout(content);
                return SectionTestHost.ReadTexts(content);
            });
        });

        Assert.Contains("game:99", texts);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Section_BoundToAnotherType_ReportsBindingErrors()
    {
        var errors = await CollectBindingErrorsAsync(() => wpf.RunAsync(() =>
        {
            var section = new CpuSection { DataContext = new object() };
            SectionTestHost.Layout(section);
            return section;
        }));

        Assert.NotEmpty(errors);
    }
}
