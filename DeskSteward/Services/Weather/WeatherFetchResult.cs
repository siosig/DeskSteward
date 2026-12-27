using DeskSteward.Models.Weather;

namespace DeskSteward.Services.Weather;

/// <summary>Reading is non-null only on success. Error is the cause to log, if any.</summary>
public sealed record WeatherFetchResult(WeatherReading? Reading, WeatherFailure Failure, Exception? Error);
