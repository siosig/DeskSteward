using System.Net;
using System.Net.Http;
using System.Text;
using DeskSteward.Services.Abstractions.Weather;
using DeskSteward.Services.Weather;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace DeskSteward.Tests.Weather;

/// <summary>Answers the forecast and reverse geocoding requests of the fetcher and counts them.</summary>
internal sealed class WeatherTestHttp(string forecastBody, string nameBody)
{
    public string ForecastBody { get; set; } = forecastBody;

    public HttpStatusCode ForecastStatus { get; set; } = HttpStatusCode.OK;

    public Exception? ForecastException { get; set; }

    public HttpStatusCode NameStatus { get; set; } = HttpStatusCode.OK;

    public int ForecastCount { get; private set; }

    public int NameCount { get; private set; }

    public Uri? LastForecast { get; private set; }

    public WeatherFetcher CreateFetcher(ILocationProvider locations, TimeProvider time)
    {
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When("*").Respond(Answer);
        var services = new ServiceCollection();
        services.AddHttpClient("weather").ConfigurePrimaryHttpMessageHandler(() => mockHttp);
        var factory = services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>();
        return new WeatherFetcher(locations, new OpenMeteoClient(factory), new RegionNameClient(factory), time);
    }

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        var uri = request.RequestUri!;
        if (uri.Host == "api.open-meteo.com")
        {
            ForecastCount++;
            LastForecast = uri;
            if (ForecastException is not null)
            {
                throw ForecastException;
            }

            return Json(ForecastStatus, ForecastBody);
        }

        NameCount++;
        return Json(NameStatus, nameBody);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
