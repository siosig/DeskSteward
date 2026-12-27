using DeskSteward.Models.Weather;

namespace DeskSteward.Services.Abstractions.Weather;

/// <summary>Finds regions by name for the manual setting.</summary>
public interface IRegionSearch
{
    Task<IReadOnlyList<WeatherRegion>> SearchAsync(string name, CancellationToken cancellationToken);
}
