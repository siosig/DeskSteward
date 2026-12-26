using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.Tests.Support;

internal sealed class StubDriveModelProvider(IReadOnlyDictionary<string, string>? models = null) : IDriveModelProvider
{
    public IReadOnlyDictionary<string, string> GetDriveModels() =>
        models ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}
