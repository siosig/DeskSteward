using DeskSteward.Models.Weather;

namespace DeskSteward.Tests.Weather;

public class WeatherModelTests
{
    private static readonly WeatherRegion Region = new("Chiyoda", "Tokyo, Japan", new GeoPoint(35.69, 139.69));

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(90, 180, true)]
    [InlineData(-90, -180, true)]
    [InlineData(90.001, 0, false)]
    [InlineData(-90.001, 0, false)]
    [InlineData(0, 180.001, false)]
    [InlineData(0, -180.001, false)]
    [InlineData(double.NaN, 0, false)]
    [InlineData(0, double.NaN, false)]
    [InlineData(double.PositiveInfinity, 0, false)]
    [InlineData(0, double.NegativeInfinity, false)]
    public void IsValid_RejectsNonFiniteAndOutOfRange(double latitude, double longitude, bool expected)
    {
        Assert.Equal(expected, new GeoPoint(latitude, longitude).IsValid);
    }

    [Theory]
    [InlineData(35.6895, 35.69)]
    [InlineData(-0.005, -0.01)]
    public void ToCoarse_RoundsBothAxesToTwoDecimals(double value, double expected)
    {
        Assert.Equal(new GeoPoint(expected, expected), new GeoPoint(value, value).ToCoarse());
    }

    [Theory]
    [InlineData("Tokyo, Japan", "Chiyoda (Tokyo, Japan)")]
    [InlineData("", "Chiyoda")]
    public void DisplayText_DependsOnDetail(string detail, string expected)
    {
        Assert.Equal(expected, (Region with { Detail = detail }).DisplayText);
    }

    [Fact]
    public void DefaultSettings_AreDisabledWithoutRegion()
    {
        Assert.Equal(new WeatherSettings(IsEnabled: false, Region: null), WeatherSettings.Default);
    }

    [Theory]
    [InlineData(WeatherCondition.Clear, new[] { 0, 1 })]
    [InlineData(WeatherCondition.PartlyCloudy, new[] { 2 })]
    [InlineData(WeatherCondition.Cloudy, new[] { 3 })]
    [InlineData(WeatherCondition.Fog, new[] { 45, 48 })]
    [InlineData(WeatherCondition.Drizzle, new[] { 51, 53, 55, 56, 57 })]
    [InlineData(WeatherCondition.Rain, new[] { 61, 63, 65, 66, 67, 80, 81, 82 })]
    [InlineData(WeatherCondition.Snow, new[] { 71, 73, 75, 77, 85, 86 })]
    [InlineData(WeatherCondition.Thunderstorm, new[] { 95, 96, 99 })]
    [InlineData(WeatherCondition.Unknown, new[] { -1, 4, 44, 100 })]
    public void ToCondition_MapsWmoCodes(WeatherCondition expected, int[] codes)
    {
        Assert.All(codes, code => Assert.Equal(expected, WmoWeatherCode.ToCondition(code)));
    }

    [Fact]
    public void ToCondition_Null_IsUnknown()
    {
        Assert.Equal(WeatherCondition.Unknown, WmoWeatherCode.ToCondition(null));
    }

    [Fact]
    public void DisabledAndLoading_CarryNeitherReadingNorFailure()
    {
        AssertState(WeatherState.Disabled, WeatherStatus.Disabled, null, WeatherFailure.None);
        AssertState(WeatherState.Loading, WeatherStatus.Loading, null, WeatherFailure.None);
    }

    [Fact]
    public void Available_CarriesReading()
    {
        var reading = new WeatherReading(Region, WeatherCondition.Clear, IsDay: true, 21.5, DateTimeOffset.UnixEpoch);

        AssertState(WeatherState.Available(reading), WeatherStatus.Available, reading, WeatherFailure.None);
    }

    [Fact]
    public void Unavailable_CarriesFailureWithoutReading()
    {
        AssertState(
            WeatherState.Unavailable(WeatherFailure.LocationDenied),
            WeatherStatus.Unavailable,
            null,
            WeatherFailure.LocationDenied);
    }

    [Fact]
    public void Unavailable_None_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WeatherState.Unavailable(WeatherFailure.None));
    }

    private static void AssertState(
        WeatherState state, WeatherStatus status, WeatherReading? reading, WeatherFailure failure)
    {
        Assert.Equal(status, state.Status);
        Assert.Equal(reading, state.Reading);
        Assert.Equal(failure, state.Failure);
    }
}
