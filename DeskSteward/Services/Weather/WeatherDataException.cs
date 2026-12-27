namespace DeskSteward.Services.Weather;

/// <summary>The provider answered, but without usable data.</summary>
public sealed class WeatherDataException : Exception
{
    public WeatherDataException()
    {
    }

    public WeatherDataException(string message)
        : base(message)
    {
    }

    public WeatherDataException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
