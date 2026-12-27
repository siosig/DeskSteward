using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using DeskSteward.Models.Display;
using DeskSteward.Models.Localization;
using DeskSteward.Models.Weather;
using DeskSteward.Tests.Support;
using DeskSteward.Views.Sections;

namespace DeskSteward.Tests.Views;

[Collection(WpfCollection.Name)]
public sealed class SectionRenderingTests(WpfFixture wpf)
{
    private sealed record RenderedTexts(
        string[] Memory,
        string[] ProcessMemory,
        string[] Cpu,
        string[] Gpu,
        string[] Temperature,
        string[] Disk,
        string[] NetworkTotal,
        string[] NetworkProcess);

    private async Task<RenderedTexts> RenderAsync(MetricsSnapshot snapshot)
    {
        using var host = new SectionTestHost(wpf);
        await host.ApplyAsync(snapshot);
        return await wpf.RunAsync(() => new RenderedTexts(
            Read<MemorySection>(host),
            Read<ProcessMemorySection>(host),
            Read<CpuSection>(host),
            Read<GpuSection>(host),
            Read<TemperatureSection>(host),
            Read<DiskSection>(host),
            Read<NetworkTotalSection>(host),
            Read<NetworkProcessSection>(host)));
    }

    private static string[] Read<T>(SectionTestHost host) where T : FrameworkElement, new() =>
        SectionTestHost.ReadTexts(host.Build<T>());

    private static WeatherReading Reading() => new(
        new WeatherRegion("Tokyo", "Japan", new GeoPoint(35.69, 139.69)),
        WeatherCondition.Clear, IsDay: true, 12.3, DateTimeOffset.UtcNow);

    [Fact]
    public async Task WeatherSection_WithReading_ShowsWeatherRegionAndAttribution()
    {
        using var host = new SectionTestHost(wpf);
        host.Weather.Publish(WeatherState.Available(Reading()));

        var texts = await wpf.RunAsync(() => Read<WeatherSection>(host));

        Assert.Contains("晴れ", texts);
        Assert.Contains("12.3°C", texts);
        Assert.Contains("Tokyo", texts);
        Assert.Contains("Open-Meteo.com", texts);
    }

    [Fact]
    public async Task WeatherSection_Disabled_IsCollapsed()
    {
        using var host = new SectionTestHost(wpf);

        var height = await wpf.RunAsync(() => host.Build<WeatherSection>().DesiredSize.Height);

        Assert.Equal(0, height);
    }

    [Theory]
    [InlineData(WeatherFailure.ServiceUnavailable, "天気を取得できません", false)]
    [InlineData(WeatherFailure.LocationUnavailable, "現在地を特定できません。⚙ の「天気」で地域を指定できます", false)]
    [InlineData(WeatherFailure.LocationDenied, "位置情報が許可されていません。Windows の設定で許可するか、⚙ の「天気」で地域を指定してください", true)]
    public async Task WeatherSection_Unavailable_ShowsMessageAndLinkOnlyWhenDenied(
        WeatherFailure failure, string message, bool hasLink)
    {
        using var host = new SectionTestHost(wpf);
        host.Weather.Publish(WeatherState.Unavailable(failure));

        var (texts, links) = await wpf.RunAsync(() =>
        {
            var shown = VisibleTextBlocks(host.Build<WeatherSection>());
            return (
                shown.SelectMany(SectionTestHost.ReadTexts).ToArray(),
                shown.SelectMany(t => t.Inlines.OfType<Hyperlink>()).Select(l => l.NavigateUri.OriginalString).ToArray());
        });

        Assert.Equal(hasLink ? [message, "Windows の位置情報の設定を開く"] : [message], texts);
        Assert.Equal(hasLink ? ["ms-settings:privacy-location"] : [], links);
    }

    [Theory]
    [InlineData(WeatherFailure.ServiceUnavailable)]
    [InlineData(WeatherFailure.LocationUnavailable)]
    [InlineData(WeatherFailure.LocationDenied)]
    public async Task WeatherSection_UnavailableAtWidth260_WrapsWithoutClipping(WeatherFailure failure)
    {
        const double width = 260;
        using var host = new SectionTestHost(wpf);
        host.Weather.Publish(WeatherState.Unavailable(failure));

        var blocks = await wpf.RunAsync(() =>
        {
            var section = host.Build<WeatherSection>();
            section.Measure(new Size(width, double.PositiveInfinity));
            section.Arrange(new Rect(0, 0, width, section.DesiredSize.Height));
            section.UpdateLayout();
            return VisibleTextBlocks(section).Select(t => (
                t.TextWrapping,
                Right: t.TranslatePoint(new Point(t.ActualWidth, 0), section).X,
                Clip: LayoutInformation.GetLayoutClip(t))).ToArray();
        });

        Assert.NotEmpty(blocks);
        Assert.All(blocks, block =>
        {
            Assert.Equal(TextWrapping.Wrap, block.TextWrapping);
            Assert.InRange(block.Right, 1, width);
            Assert.Null(block.Clip);
        });
    }

    [Fact]
    public async Task WeatherFailure_LeavesOtherSectionsUnchanged()
    {
        using var host = new SectionTestHost(wpf);
        await host.ApplyAsync(SampleSnapshots.Full());
        string[] Others() =>
        [
            .. Read<MemorySection>(host), .. Read<ProcessMemorySection>(host),
            .. Read<CpuSection>(host), .. Read<GpuSection>(host),
            .. Read<TemperatureSection>(host), .. Read<DiskSection>(host),
            .. Read<NetworkTotalSection>(host), .. Read<NetworkProcessSection>(host),
        ];
        var before = await wpf.RunAsync(Others);

        host.Weather.Publish(WeatherState.Unavailable(WeatherFailure.ServiceUnavailable));
        var after = await wpf.RunAsync(Others);

        Assert.Equal(before, after);
    }

    // The window is never shown, so IsVisible is always false; follow Visibility up to the root instead.
    private static TextBlock[] VisibleTextBlocks(FrameworkElement root) =>
        [.. Descendants(root).OfType<TextBlock>().Where(IsShown)];

    private static bool IsShown(DependencyObject node)
    {
        for (DependencyObject? current = node; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement { Visibility: not Visibility.Visible })
                return false;
        }

        return true;
    }

    [Fact]
    public async Task Sections_InitialSnapshot_ShowPlaceholders()
    {
        var texts = await RenderAsync(SampleSnapshots.Initial());

        Assert.Equal(["メモリ:", "0.00", " / ", "0.00", " ", "0%", "ページファイル:", "0.00", " / ", "0.00", " ", "0%"], texts.Memory);
        Assert.Equal(["m: メモリ ", "最小 ", "--", "  最大 ", "--", "  平均 ", "--"], texts.ProcessMemory);
        Assert.Equal(
            [
                "CPU:", "--", "  0.0%", "最小 ", "--", "  最大 ", "--", "  平均 ", "--",
                "C1 ", "%", "C2 ", "%", "C3 ", "%", "DPC ", "%", "Int ", "%",
            ],
            texts.Cpu);
        Assert.Equal(["GPU:", "--", "  0.00%", "最小 ", "--", "  最大 ", "--", "  平均 ", "--"], texts.Gpu);
        Assert.Equal(
            [
                "マザー: ", "SYS ", "--", "  CPU ", "--", "  MOS ", "--",
                "PCH ", "--", "  Sock ", "--", "  PCIe ", "--",
                "M2 ", "--", "  Fan1 ", "--",
                "最小 ", "--", "  最大 ", "--", "  平均 ", "--",
            ],
            texts.Temperature);
        Assert.Empty(texts.Disk);
        Assert.Equal(["通信:", "", "↓ ", "0.00", "  ↑ ", "0.00"], texts.NetworkTotal);
        Assert.Equal(["N: ネットワーク"], texts.NetworkProcess);
    }

    [Fact]
    public async Task Sections_FullSnapshot_ShowEveryValue()
    {
        var texts = await RenderAsync(SampleSnapshots.Full());

        Assert.Equal(["メモリ:", "24.00G", " / ", "32.00G", " ", "75%", "ページファイル:", "2.00G", " / ", "8.00G", " ", "25%"], texts.Memory);
        Assert.Equal(
            ["m: メモリ ", "最小 ", "38°C", "  最大 ", "82°C", "  平均 ", "45°C", "chrome:1234", "1.50G", "code:42", "512.00M"],
            texts.ProcessMemory);
        Assert.Equal(
            [
                "CPU:", "55.5°C", "  12.5%", "最小 ", "50°C", "  最大 ", "60°C", "  平均 ", "55°C",
                "C1 ", "10%", "C2 ", "20%", "C3 ", "30%", "DPC ", "1%", "Int ", "2%",
                "chrome:1234", "12.3%",
            ],
            texts.Cpu);
        Assert.Equal(
            ["GPU:", "48.0°C", "  33.25%", "最小 ", "47°C", "  最大 ", "85°C", "  平均 ", "66°C", "game:99", "30.5%"],
            texts.Gpu);
        Assert.Equal(
            [
                "マザー: ", "SYS ", "35°C", "  CPU ", "41°C", "  MOS ", "52°C",
                "PCH ", "44°C", "  Sock ", "39°C", "  PCIe ", "36°C",
                "M2 ", "81°C", "  Fan1 ", "1200rpm",
                "最小 ", "35°C", "  最大 ", "81°C", "  平均 ", "47°C",
            ],
            texts.Temperature);
        Assert.Equal(["C:", "38°C", "↑ ", "1.00M", " ↓ ", "2.00k", "12.5 IOPS", "7%"], texts.Disk);
        Assert.Equal(["通信:", "Ethernet", "↓ ", "3.00M", "  ↑ ", "1.00k"], texts.NetworkTotal);
        Assert.Equal(["N: ネットワーク", "chrome:1234", "↑", "2.00k", " ↓", "5.00M"], texts.NetworkProcess);
    }

    [Fact]
    public async Task Sections_NullTemperaturesAndUsage_ShowPlaceholders()
    {
        var texts = await RenderAsync(SampleSnapshots.WithoutTemperaturesAndUsage());

        Assert.Equal(["メモリ:", "24.00G", " / ", "32.00G", " ", "75%", "ページファイル:", "2.00G", " / ", "8.00G", " ", "25%"], texts.Memory);
        Assert.Equal(["m: メモリ ", "最小 ", "--", "  最大 ", "--", "  平均 ", "--", "idle:7", "---"], texts.ProcessMemory);
        Assert.Equal(
            [
                "CPU:", "--", "  0.0%", "最小 ", "--", "  最大 ", "--", "  平均 ", "--",
                "C1 ", "%", "C2 ", "%", "C3 ", "%", "DPC ", "%", "Int ", "%",
                "idle:7", "%",
            ],
            texts.Cpu);
        Assert.Equal(["GPU:", "--", "  0.00%", "最小 ", "--", "  最大 ", "--", "  平均 ", "--"], texts.Gpu);
        Assert.Equal(["D:", "0°C", "↑ ", "---", " ↓ ", "---", " IOPS", "%"], texts.Disk);
        Assert.Equal(["通信:", "Ethernet", "↓ ", "0.00", "  ↑ ", "0.00"], texts.NetworkTotal);
    }

    [Fact]
    public async Task MemoryBars_ArrangedAt300_ScaleWithUsage()
    {
        using var host = new SectionTestHost(wpf);
        await host.ApplyAsync(SampleSnapshots.Full());

        var (memory, pagefile) = await wpf.RunAsync(() =>
        {
            var section = host.Build<MemorySection>();
            return (((Border)section.FindName("MemBar")).Width, ((Border)section.FindName("PageBar")).Width);
        });

        Assert.Equal(210, memory);
        Assert.Equal(70, pagefile);
    }

    [Fact]
    public async Task NetworkSparkline_TwoSnapshots_PlotsTwoPointsAtTheRightEdge()
    {
        using var host = new SectionTestHost(wpf);
        await host.ApplyAsync(SampleSnapshots.Network(recv: 100, send: 50), SampleSnapshots.Network(recv: 200, send: 0));

        var (rx, tx) = await wpf.RunAsync(() =>
        {
            var section = host.Build<NetworkTotalSection>();
            return (Points(section, "NetRxLine"), Points(section, "NetTxLine"));
        });

        const double step = 266.0 / 29;
        AssertPoints([(28 * step, 7.5), (29 * step, 0)], rx);
        AssertPoints([(28 * step, 18.75), (29 * step, 15)], tx);
    }

    [Fact]
    public async Task StatRows_FullSnapshot_FitInsideTheSectionWidth()
    {
        // Window 300 - window border 2 - section margin 12 - border 2 - padding 20.
        const double available = 264;
        using var host = new SectionTestHost(wpf);
        await host.ApplyAsync(SampleSnapshots.Full());

        var widths = await wpf.RunAsync(() => new[]
        {
            StatRowWidth(host.Build<CpuSection>()),
            StatRowWidth(host.Build<GpuSection>()),
            StatRowWidth(host.Build<ProcessMemorySection>()),
            StatRowWidth(host.Build<TemperatureSection>()),
        });

        Assert.All(widths, width => Assert.InRange(width, 1, available));
    }

    private static double StatRowWidth(FrameworkElement section)
    {
        var label = Descendants(section).OfType<TextBlock>().Single(t => t.Text == UiStrings.Stat_Min);
        var row = Assert.IsType<StackPanel>(VisualTreeHelper.GetParent(label));
        Assert.Equal(Orientation.Horizontal, row.Orientation);
        row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return row.DesiredSize.Width;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }

    private static (double X, double Y)[] Points(FrameworkElement section, string name) =>
        [.. ((Polyline)section.FindName(name)).Points.Select(p => (p.X, p.Y))];

    private static void AssertPoints((double X, double Y)[] expected, (double X, double Y)[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].X, actual[i].X, 6);
            Assert.Equal(expected[i].Y, actual[i].Y, 6);
        }
    }
}
