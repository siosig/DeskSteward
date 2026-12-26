namespace DeskSteward.Services.Abstractions.Power;

public interface IPowerToggleListener : IDisposable
{
    void Start(Action onSignaled);
}
