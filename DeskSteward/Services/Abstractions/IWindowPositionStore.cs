namespace DeskSteward.Services.Abstractions;

/// <summary>Saves and restores window position and width.</summary>
public interface IWindowPositionStore
{
    WindowPosition? Load();
    void Save(WindowPosition position);
}

public readonly record struct WindowPosition(double Left, double Top, double Width);
