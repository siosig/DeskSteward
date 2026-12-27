using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using DeskSteward.Models.Weather;

namespace DeskSteward.Services.Weather;

/// <summary>Names a position through BigDataCloud. Its terms allow only the position read from the OS.</summary>
public sealed class RegionNameClient(IHttpClientFactory httpClientFactory)
{
    private const string ClientName = "weather";
    private const string ReverseUrl = "https://api.bigdatacloud.net/data/reverse-geocode-client";
    private const string Japanese = "ja";
    private const string English = "en";

    public async Task<WeatherRegion> ResolveAsync(GeoPoint location, CancellationToken cancellationToken)
    {
        var coarse = location.ToCoarse();
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Japanese ? Japanese : English;
        var url = string.Create(
            CultureInfo.InvariantCulture,
            $"{ReverseUrl}?latitude={coarse.Latitude:F2}&longitude={coarse.Longitude:F2}&localityLanguage={language}");

        using var client = httpClientFactory.CreateClient(ClientName);
        var response = await client.GetFromJsonAsync(url, WeatherJsonContext.Default.ReverseGeocodeResponse, cancellationToken);

        var name = new[] { response?.Locality, response?.City, response?.PrincipalSubdivision, response?.CountryName }
            .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate))
            ?? throw new WeatherDataException("The position has no region name.");

        var detail = OpenMeteoClient.JoinDetail(name, response!.City, response.PrincipalSubdivision, response.CountryName);
        return new WeatherRegion(name, detail, coarse);
    }
}
