namespace DeskSteward.Services.Abstractions;

/// <summary>User settings that can be changed from the UI.</summary>
public interface IUserSettings
{
    string FontFamilyName { get; set; }
    double FontSize { get; set; }
    bool IsCalendarExpanded { get; set; }
    void Save();
}
