using DeskSteward.Models.Weather;

namespace DeskSteward.Services.Abstractions.Weather;

public enum LocationStatus { Found, Denied, Unavailable }

/// <summary>Location is non-null only when the status is Found.</summary>
public sealed record LocationResult(LocationStatus Status, GeoPoint? Location);
