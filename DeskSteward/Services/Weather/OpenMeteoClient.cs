using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions.Weather;

namespace DeskSteward.Services.Weather;

/// <summary>Reads the current weather and finds regions through Open-Meteo.</summary>
public sealed class OpenMeteoClient(IHttpClientFactory httpClientFactory) : IRegionSearch
{
    private const string ClientName = "weather";
    private const string ForecastUrl = "https://api.open-meteo.com/v1/forecast";
    private const string SearchUrl = "https://geocoding-api.open-meteo.com/v1/search";
    private const string Japanese = "ja";
    private const string English = "en";
    private const string CitySuffix = "市";
    private const string MunicipalitySuffixes = "市区町村";
    private const double MinTemperature = -100;
    private const double MaxTemperature = 70;
    private const int MinTermLength = 2;
    private const int MaxRegions = 20;

    public async Task<CurrentWeather> GetCurrentAsync(GeoPoint location, CancellationToken cancellationToken)
    {
        var coarse = location.ToCoarse();
        var url = string.Create(
            CultureInfo.InvariantCulture,
            $"{ForecastUrl}?latitude={coarse.Latitude:F2}&longitude={coarse.Longitude:F2}&current=temperature_2m,weather_code,is_day");

        using var client = httpClientFactory.CreateClient(ClientName);
        var response = await client.GetFromJsonAsync(url, WeatherJsonContext.Default.ForecastResponse, cancellationToken);

        if (response?.Current is not { Temperature: { } temperature } current
            || temperature is not (>= MinTemperature and <= MaxTemperature))
        {
            throw new WeatherDataException("The forecast has no usable temperature.");
        }

        return new CurrentWeather(
            WmoWeatherCode.ToCondition(current.WeatherCode), current.IsDay != 0, temperature);
    }

    public async Task<IReadOnlyList<WeatherRegion>> SearchAsync(string name, CancellationToken cancellationToken)
    {
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Japanese ? Japanese : English;
        using var client = httpClientFactory.CreateClient(ClientName);
        var responses = await Task.WhenAll(SearchTerms(name.Trim(), language)
            .Select(term => client.GetFromJsonAsync(
                $"{SearchUrl}?name={Uri.EscapeDataString(term)}&count=10&language={language}&format=json",
                WeatherJsonContext.Default.GeocodingResponse,
                cancellationToken)));

        return
        [
            .. responses
                .SelectMany(response => response?.Results ?? [])
                .Select(ToCandidate)
                .OfType<Candidate>()
                .DistinctBy(candidate => (candidate.Region.Location.ToCoarse(), candidate.Region.Name))
                .OrderByDescending(candidate => candidate.Population ?? long.MinValue)
                .Take(MaxRegions)
                .Select(candidate => candidate.Region),
        ];
    }

    private static IEnumerable<string> SearchTerms(string input, string language)
    {
        if (input.Length == 0)
        {
            return [];
        }

        string[] terms;
        if (language != Japanese || input.Contains(','))
        {
            terms = [input];
        }
        else if (input.Length >= MinTermLength && MunicipalitySuffixes.Contains(input[^1]))
        {
            terms = [input, input[..^1]];
        }
        else
        {
            terms = [input, input + CitySuffix];
        }

        return terms.Where(term => term.Length >= MinTermLength);
    }

    private static Candidate? ToCandidate(GeocodingResult? result)
    {
        if (result is not { Latitude: { } latitude, Longitude: { } longitude }
            || string.IsNullOrWhiteSpace(result.Name))
        {
            return null;
        }

        var location = new GeoPoint(latitude, longitude);
        if (!location.IsValid)
        {
            return null;
        }

        var detail = JoinDetail(result.Name, result.Admin2, result.Admin1, result.Country);
        return new Candidate(new WeatherRegion(result.Name, detail, location), result.Population);
    }

    /// <summary>Joins the parent areas, skipping blanks and repetitions of the name or of each other.</summary>
    internal static string JoinDetail(string name, params ReadOnlySpan<string?> areas)
    {
        var parts = new List<string>(areas.Length);
        foreach (var area in areas)
        {
            if (!string.IsNullOrWhiteSpace(area) && area != name && !parts.Contains(area))
            {
                parts.Add(area);
            }
        }

        return string.Join(", ", parts);
    }

    private sealed record Candidate(WeatherRegion Region, long? Population);
}
