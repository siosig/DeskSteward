namespace DeskSteward.Services.Abstractions;

/// <summary>Handles the list of available fonts and the on-screen text resources.</summary>
public interface IAppFontService
{
    IReadOnlyList<string> GetInstalledFamilies();
    void Apply(string familyName, double size);
}
