using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions.Weather;

namespace DeskSteward.Tests.Support.Features;

internal sealed class FakeLocationProvider : ILocationProvider
{
    public LocationResult Result { get; set; } =
        new(LocationStatus.Found, new GeoPoint(35.6895, 139.6917));

    public int CallCount { get; private set; }

    public Task<LocationResult> GetCurrentAsync(CancellationToken cancellationToken)
    {
        CallCount++;
        return Task.FromResult(Result);
    }
}

internal sealed class FakeRegionSearch : IRegionSearch
{
    public IReadOnlyList<WeatherRegion> Results { get; set; } = [];

    public Exception? Failure { get; set; }

    public List<string> Queries { get; } = [];

    public Task<IReadOnlyList<WeatherRegion>> SearchAsync(string name, CancellationToken cancellationToken)
    {
        Queries.Add(name);
        return Failure is null
            ? Task.FromResult(Results)
            : Task.FromException<IReadOnlyList<WeatherRegion>>(Failure);
    }
}

internal sealed class FakeWeatherMonitor : IWeatherMonitor
{
    public WeatherState Current { get; set; } = WeatherState.Disabled;

    public int RefreshCount { get; private set; }

    public event Action? Changed;

    public void Publish(WeatherState state)
    {
        Current = state;
        Changed?.Invoke();
    }

    public void RequestRefresh() => RefreshCount++;
}
