using System.Windows.Threading;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions.Weather;
using Windows.Devices.Geolocation;

namespace DeskSteward.Infrastructure.Weather;

/// <summary>Reads the current position from the Windows location service.</summary>
internal sealed class WindowsLocationProvider(Dispatcher dispatcher) : ILocationProvider
{
    private static readonly TimeSpan MaximumAge = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan PositionTimeout = TimeSpan.FromSeconds(8);

    public async Task<LocationResult> GetCurrentAsync(CancellationToken cancellationToken)
    {
        try
        {
            var access = await RequestAccessAsync(cancellationToken).ConfigureAwait(false);
            return access switch
            {
                GeolocationAccessStatus.Allowed => await ReadPositionAsync(cancellationToken).ConfigureAwait(false),
                GeolocationAccessStatus.Denied => Failed(LocationStatus.Denied),
                _ => Failed(LocationStatus.Unavailable),
            };
        }
        catch (UnauthorizedAccessException)
        {
            return Failed(LocationStatus.Denied);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Timeouts and the like arrive as COM exceptions whose types cannot be enumerated.
            return Failed(LocationStatus.Unavailable);
        }
    }

    // The consent prompt must be requested on the UI thread. It waits for the user, so it has no time limit.
    private async Task<GeolocationAccessStatus> RequestAccessAsync(CancellationToken cancellationToken)
    {
        var request = await dispatcher.InvokeAsync(
            () => Geolocator.RequestAccessAsync().AsTask(cancellationToken),
            DispatcherPriority.Normal,
            cancellationToken);
        return await request.ConfigureAwait(false);
    }

    private static async Task<LocationResult> ReadPositionAsync(CancellationToken cancellationToken)
    {
        var geolocator = new Geolocator { DesiredAccuracy = PositionAccuracy.Default };
        var geoposition = await geolocator.GetGeopositionAsync(MaximumAge, PositionTimeout)
            .AsTask(cancellationToken)
            .ConfigureAwait(false);
        var position = geoposition.Coordinate.Point.Position;
        var point = new GeoPoint(position.Latitude, position.Longitude);
        return point.IsValid ? new LocationResult(LocationStatus.Found, point) : Failed(LocationStatus.Unavailable);
    }

    private static LocationResult Failed(LocationStatus status) => new(status, null);
}
