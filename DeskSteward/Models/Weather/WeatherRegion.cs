namespace DeskSteward.Models.Weather;

/// <summary>A place with the name shown to the user. Detail holds the parent areas and may be empty.</summary>
public sealed record WeatherRegion(string Name, string Detail, GeoPoint Location)
{
    /// <summary>"Name (Detail)", or only the name when there is no detail.</summary>
    public string DisplayText => Detail.Length == 0 ? Name : $"{Name} ({Detail})";
}
