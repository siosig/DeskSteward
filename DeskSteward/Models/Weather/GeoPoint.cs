namespace DeskSteward.Models.Weather;

/// <summary>A position in degrees.</summary>
public readonly record struct GeoPoint(double Latitude, double Longitude)
{
    private const double MaxLatitude = 90;
    private const double MaxLongitude = 180;
    private const int CoarseDecimals = 2;

    /// <summary>False for NaN, infinity, and values outside ±90 / ±180.</summary>
    public bool IsValid => Math.Abs(Latitude) <= MaxLatitude && Math.Abs(Longitude) <= MaxLongitude;

    /// <summary>Rounded to two decimals (about 1 km), so that the exact position never leaves the PC.</summary>
    public GeoPoint ToCoarse() => new(Round(Latitude), Round(Longitude));

    private static double Round(double value) => Math.Round(value, CoarseDecimals, MidpointRounding.AwayFromZero);
}
