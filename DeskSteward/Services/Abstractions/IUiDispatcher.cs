namespace DeskSteward.Services.Abstractions;

/// <summary>Runs work on the UI thread and allows waiting for its completion.</summary>
public interface IUiDispatcher
{
    Task InvokeAsync(Action action);
}
