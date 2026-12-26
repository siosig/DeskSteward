namespace DeskSteward.Tests.Support;

// Do not run tests in parallel when they use OS-wide shared state, such as hooks and the registry.
[CollectionDefinition("OsState", DisableParallelization = true)]
public sealed class OsStateTests;
