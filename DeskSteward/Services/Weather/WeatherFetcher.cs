using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions.Weather;

namespace DeskSteward.Services.Weather;

/// <summary>Performs one fetch: position, current weather, and the region name. Not called concurrently.</summary>
public sealed class WeatherFetcher(
    ILocationProvider locations, OpenMeteoClient weather, RegionNameClient names, TimeProvider timeProvider)
{
    private static readonly TimeSpan NameTimeout = TimeSpan.FromSeconds(3);

    private (GeoPoint Location, string Language, WeatherRegion Region)? _lastName;

    public async Task<WeatherFetchResult> FetchAsync(WeatherRegion? manualRegion, CancellationToken cancellationToken)
    {
        GeoPoint location;
        Task<WeatherRegion> naming;
        if (manualRegion is not null)
        {
            location = manualRegion.Location;
            naming = Task.FromResult(manualRegion);
        }
        else
        {
            var found = await locations.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
            if (found is not { Status: LocationStatus.Found, Location: { } current })
            {
                var failure = found.Status == LocationStatus.Denied
                    ? WeatherFailure.LocationDenied
                    : WeatherFailure.LocationUnavailable;
                return new WeatherFetchResult(null, failure, null);
            }

            location = current.ToCoarse();
            naming = NameAsync(location, cancellationToken);
        }

        CurrentWeather now;
        try
        {
            now = await weather.GetCurrentAsync(location, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (IsProviderFailure(error, cancellationToken))
        {
            await naming.ConfigureAwait(false);
            return new WeatherFetchResult(null, WeatherFailure.ServiceUnavailable, error);
        }

        var region = await naming.ConfigureAwait(false);
        var reading = new WeatherReading(
            region, now.Condition, now.IsDay, now.TemperatureCelsius, timeProvider.GetUtcNow());
        return new WeatherFetchResult(reading, WeatherFailure.None, null);
    }

    private async Task<WeatherRegion> NameAsync(GeoPoint location, CancellationToken cancellationToken)
    {
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (_lastName is { } last && last.Location == location && last.Language == language)
        {
            return last.Region;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(NameTimeout);
        try
        {
            var region = await names.ResolveAsync(location, timeout.Token).ConfigureAwait(false);
            _lastName = (location, language, region);
            return region;
        }
        catch (Exception error) when (IsProviderFailure(error, cancellationToken))
        {
            var coordinates = string.Create(
                CultureInfo.InvariantCulture, $"{location.Latitude:F2}, {location.Longitude:F2}");
            return new WeatherRegion(coordinates, "", location);
        }
    }

    // A canceled token from the caller is not a provider failure; a timeout of the client or of the name is.
    private static bool IsProviderFailure(Exception error, CancellationToken cancellationToken) =>
        error is HttpRequestException or JsonException or WeatherDataException
        || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
