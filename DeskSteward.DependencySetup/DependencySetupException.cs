namespace DeskSteward.DependencySetup;

/// <summary>An expected failure: the message is the detail shown to the user, with what to do about it.</summary>
internal sealed class DependencySetupException(string detail, string remedy, Exception? inner = null)
    : Exception(detail, inner)
{
    public string Remedy { get; } = remedy;
}
