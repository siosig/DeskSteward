namespace DeskSteward.Services.Abstractions;

public interface ISettingsWindowOpener
{
    /// <summary>Call on the UI thread.</summary>
    void Open();
}
