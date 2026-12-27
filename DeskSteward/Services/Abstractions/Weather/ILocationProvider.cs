using DeskSteward.Models.Weather;

namespace DeskSteward.Services.Abstractions.Weather;

/// <summary>Reads the current position from the OS.</summary>
public interface ILocationProvider
{
    Task<LocationResult> GetCurrentAsync(CancellationToken cancellationToken);
}
