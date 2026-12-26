namespace WindowsMetrics.Models.StartupApps;

public enum StartupAppState
{
    NotRun,
    Waiting,
    Launched,
    AlreadyRunning,
    Placed,
    PlacedWithoutDesktop,
    FileNotFound,
    ElevationRequired,
    LaunchFailed,
    WindowNotFound,
    AccessDenied,
    NotKept,
}

public sealed class StartupAppStatusSnapshot
{
    private readonly Dictionary<string, StartupAppState> _states;

    private StartupAppStatusSnapshot(IReadOnlyDictionary<string, StartupAppState> states)
    {
        _states = new(states, StringComparer.OrdinalIgnoreCase);
    }

    public static StartupAppStatusSnapshot Empty { get; } = new(new Dictionary<string, StartupAppState>());

    public StartupAppState GetState(string exeFileName) =>
        _states.GetValueOrDefault(exeFileName, StartupAppState.NotRun);

    public StartupAppStatusSnapshot With(string exeFileName, StartupAppState state)
    {
        Dictionary<string, StartupAppState> states = new(_states, StringComparer.OrdinalIgnoreCase)
        {
            [exeFileName] = state,
        };
        return new StartupAppStatusSnapshot(states);
    }
}
