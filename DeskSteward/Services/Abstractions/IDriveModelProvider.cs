namespace DeskSteward.Services.Abstractions;

/// <summary>Returns a table mapping drive letters to physical disk model names.</summary>
public interface IDriveModelProvider
{
    // Keys are drive letters without a colon (case-insensitive). On failure, returns only what was obtained.
    IReadOnlyDictionary<string, string> GetDriveModels();
}
