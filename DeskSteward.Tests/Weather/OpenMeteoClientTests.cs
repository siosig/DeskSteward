using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Weather;

namespace DeskSteward.Tests.Weather;

public class OpenMeteoClientTests
{
    private static readonly GeoPoint Tokyo = new(35.6812, 139.7671);

    private readonly List<Uri> _requests = [];

    private OpenMeteoClient BuildClient(Func<Uri, string> body, HttpStatusCode status = HttpStatusCode.OK)
    {
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When("*").Respond(request =>
        {
            var uri = request.RequestUri!;
            lock (_requests)
            {
                _requests.Add(uri);
            }

            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body(uri), Encoding.UTF8, "application/json"),
            };
        });

        var services = new ServiceCollection();
        services.AddHttpClient("weather").ConfigurePrimaryHttpMessageHandler(() => mockHttp);
        var provider = services.BuildServiceProvider();
        return new OpenMeteoClient(provider.GetRequiredService<IHttpClientFactory>());
    }

    private static string Forecast(string current) => "{\"current\":{" + current + "}}";

    private static string Place(
        string name, double latitude, double longitude, long? population = null,
        string? country = null, string? admin1 = null, string? admin2 = null)
    {
        var json = new System.Text.Json.Nodes.JsonObject
        {
            ["name"] = name,
            ["latitude"] = latitude,
            ["longitude"] = longitude,
            ["population"] = population,
            ["country"] = country,
            ["admin1"] = admin1,
            ["admin2"] = admin2,
        };
        return json.ToJsonString();
    }

    private static string Results(params string[] places) => "{\"results\":[" + string.Join(',', places) + "]}";

    private static string Term(Uri uri) =>
        Uri.UnescapeDataString(uri.Query.TrimStart('?').Split('&')[0]["name=".Length..]);

    private static async Task<IReadOnlyList<WeatherRegion>> SearchAsync(OpenMeteoClient client, string name, string culture)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        try
        {
            return await client.SearchAsync(name, TestContext.Current.CancellationToken);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public async Task GetCurrentAsync_SendsCoarseInvariantCoordinates()
    {
        var client = BuildClient(_ => Forecast("\"temperature_2m\":0.8,\"weather_code\":0,\"is_day\":0"));
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var current = await client.GetCurrentAsync(Tokyo, TestContext.Current.CancellationToken);

            Assert.Equal(new CurrentWeather(WeatherCondition.Clear, IsDay: false, 0.8), current);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Equal(
            "https://api.open-meteo.com/v1/forecast?latitude=35.68&longitude=139.77&current=temperature_2m,weather_code,is_day",
            Assert.Single(_requests).AbsoluteUri);
    }

    [Fact]
    public async Task GetCurrentAsync_MissingDayFlagAndCode_IsDaytimeAndUnknown()
    {
        var client = BuildClient(_ => Forecast("\"temperature_2m\":12.5"));

        var current = await client.GetCurrentAsync(Tokyo, TestContext.Current.CancellationToken);

        Assert.Equal(new CurrentWeather(WeatherCondition.Unknown, IsDay: true, 12.5), current);
    }

    [Theory]
    [InlineData(-100)]
    [InlineData(70)]
    public async Task GetCurrentAsync_TemperatureOnTheLimit_IsAccepted(double temperature)
    {
        var client = BuildClient(_ => Forecast(
            "\"temperature_2m\":" + temperature.ToString(CultureInfo.InvariantCulture)));

        var current = await client.GetCurrentAsync(Tokyo, TestContext.Current.CancellationToken);

        Assert.Equal(temperature, current.TemperatureCelsius);
    }

    [Theory]
    [InlineData("""{"current":{"weather_code":0}}""")]
    [InlineData("""{"current":{"temperature_2m":-100.1}}""")]
    [InlineData("""{"current":{"temperature_2m":70.1}}""")]
    [InlineData("{}")]
    [InlineData("null")]
    public async Task GetCurrentAsync_UnusableData_Throws(string body)
    {
        var client = BuildClient(_ => body);

        await Assert.ThrowsAsync<WeatherDataException>(
            () => client.GetCurrentAsync(Tokyo, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetCurrentAsync_ErrorStatus_ThrowsHttpRequestException()
    {
        var client = BuildClient(_ => "{}", HttpStatusCode.TooManyRequests);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetCurrentAsync(Tokyo, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("ja-JP", "横浜", new[] { "横浜", "横浜市" })]
    [InlineData("ja-JP", " 札幌市 ", new[] { "札幌市", "札幌" })]
    [InlineData("ja-JP", "津", new[] { "津市" })]
    [InlineData("ja-JP", "津市", new[] { "津市" })]
    [InlineData("ja-JP", "横浜,神奈川", new[] { "横浜,神奈川" })]
    [InlineData("en-US", "横浜", new[] { "横浜" })]
    [InlineData("fr-FR", "Paris", new[] { "Paris" })]
    [InlineData("en-US", "a", new string[0])]
    [InlineData("ja-JP", "  ", new string[0])]
    public async Task SearchAsync_SendsTheTermsForTheLanguage(string culture, string input, string[] expected)
    {
        var client = BuildClient(_ => "{}");

        var regions = await SearchAsync(client, input, culture);

        Assert.Empty(regions);
        Assert.Equal(expected.Order(), _requests.Select(Term).Order());
        var language = culture.StartsWith("ja", StringComparison.Ordinal) ? "ja" : "en";
        Assert.All(_requests, uri => Assert.EndsWith($"&count=10&language={language}&format=json", uri.Query));
    }

    [Fact]
    public async Task SearchAsync_BuildsDetailWithoutEmptyOrRepeatedAreas()
    {
        var client = BuildClient(_ => Results(
            Place("Yokohama", 35.44, 139.64, country: "Japan", admin1: "Kanagawa", admin2: "Yokohama"),
            Place("Kyoto", 35.01, 135.77, country: "Japan", admin1: "Japan", admin2: "")));

        var regions = await SearchAsync(client, "x,y", "en-US");

        Assert.Equal(["Kanagawa, Japan", "Japan"], regions.Select(r => r.Detail));
    }

    [Fact]
    public async Task SearchAsync_DropsInvalidAndDuplicateItemsAndOrdersByPopulation()
    {
        var client = BuildClient(uri => Term(uri) == "横浜"
            ? Results(
                Place("", 1, 1, 9000),
                Place("範囲外", 91, 1, 9000),
                Place("人口なし1", 1, 1),
                Place("小", 2, 2, 10),
                Place("横浜", 35.441, 139.641, 100))
            : Results(
                Place("横浜", 35.442, 139.642, 999),
                Place("人口なし2", 3, 3),
                Place("大", 4, 4, 500)));

        var regions = await SearchAsync(client, "横浜", "ja-JP");

        Assert.Equal(["大", "横浜", "小", "人口なし1", "人口なし2"], regions.Select(r => r.Name));
        Assert.Equal(new GeoPoint(35.441, 139.641), regions[1].Location);
    }

    [Fact]
    public async Task SearchAsync_ReturnsAtMostTwentyRegions()
    {
        var client = BuildClient(uri => Results(
            [.. Enumerable.Range(0, 15).Select(i => Place($"{Term(uri)}{i}", i, i, i))]));

        var regions = await SearchAsync(client, "横浜", "ja-JP");

        Assert.Equal(20, regions.Count);
    }

    [Fact]
    public async Task SearchAsync_OneTermFails_Throws()
    {
        var client = BuildClient(uri => Term(uri) == "横浜市" ? "not json" : "{}");

        await Assert.ThrowsAsync<System.Text.Json.JsonException>(() => SearchAsync(client, "横浜", "ja-JP"));
    }
}
