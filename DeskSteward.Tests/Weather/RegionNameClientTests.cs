using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Weather;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace DeskSteward.Tests.Weather;

public class RegionNameClientTests
{
    private static readonly GeoPoint Tokyo = new(35.6895, 139.6917);

    private readonly List<Uri> _requests = [];

    private RegionNameClient Build(string json)
    {
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When("*").Respond(request =>
        {
            _requests.Add(request.RequestUri!);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        });
        var services = new ServiceCollection();
        services.AddHttpClient("weather").ConfigurePrimaryHttpMessageHandler(() => mockHttp);
        return new RegionNameClient(services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>());
    }

    [Theory]
    [InlineData("""{"locality":"Shinjuku","city":"Tokyo","countryName":"Japan"}""", "Shinjuku", "Tokyo, Japan")]
    [InlineData("""{"locality":"","city":"Tokyo","principalSubdivision":"Tokyo","countryName":"Japan"}""", "Tokyo", "Japan")]
    [InlineData("""{"locality":" ","principalSubdivision":"Kanto"}""", "Kanto", "")]
    [InlineData("""{"countryName":"Japan"}""", "Japan", "")]
    public async Task Resolve_UsesTheFirstNonBlankName(string json, string name, string detail)
    {
        var region = await Build(json).ResolveAsync(Tokyo, TestContext.Current.CancellationToken);

        Assert.Equal(name, region.Name);
        Assert.Equal(detail, region.Detail);
        Assert.Equal(new GeoPoint(35.69, 139.69), region.Location);
    }

    [Fact]
    public async Task Resolve_AllBlank_Throws()
    {
        var client = Build("""{"locality":"","city":""}""");

        await Assert.ThrowsAsync<WeatherDataException>(
            () => client.ResolveAsync(Tokyo, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("ja-JP", "ja")]
    [InlineData("fr-FR", "en")]
    public async Task Resolve_SendsCoarsePositionAndLanguage(string culture, string language)
    {
        var client = Build("""{"city":"Tokyo"}""");
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        try
        {
            await client.ResolveAsync(Tokyo, TestContext.Current.CancellationToken);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }

        Assert.Equal($"?latitude=35.69&longitude=139.69&localityLanguage={language}", Assert.Single(_requests).Query);
    }
}
