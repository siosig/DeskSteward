namespace DeskSteward.Models.Weather;

/// <summary>What the weather section shows.</summary>
public sealed record WeatherState
{
    private WeatherState(WeatherStatus status, WeatherReading? reading, WeatherFailure failure)
    {
        Status = status;
        Reading = reading;
        Failure = failure;
    }

    /// <summary>The display is turned off.</summary>
    public static WeatherState Disabled { get; } = new(WeatherStatus.Disabled, null, WeatherFailure.None);

    /// <summary>Waiting for the first result.</summary>
    public static WeatherState Loading { get; } = new(WeatherStatus.Loading, null, WeatherFailure.None);

    /// <summary>Current phase.</summary>
    public WeatherStatus Status { get; }

    /// <summary>Non-null only when available.</summary>
    public WeatherReading? Reading { get; }

    /// <summary>Not None only when unavailable.</summary>
    public WeatherFailure Failure { get; }

    /// <summary>A state showing the reading.</summary>
    public static WeatherState Available(WeatherReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        return new(WeatherStatus.Available, reading, WeatherFailure.None);
    }

    /// <summary>A state without a reading, with the reason.</summary>
    public static WeatherState Unavailable(WeatherFailure failure)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(failure, WeatherFailure.None);
        return new(WeatherStatus.Unavailable, null, failure);
    }
}
