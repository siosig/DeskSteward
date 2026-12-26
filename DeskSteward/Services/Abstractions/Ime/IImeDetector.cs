using DeskSteward.Models.Ime;

namespace DeskSteward.Services.Abstractions.Ime;

public interface IImeDetector
{
    ImeDetectionResult GetCurrentImeState(LanguageType? trackedLanguageForTerminal);
}

public readonly record struct ImeDetectionResult(
    LanguageInfo State,
    bool ReliableStatus,
    nint ForegroundWindow,
    uint ForegroundThreadId,
    nint QueryWindow,
    uint QueryThreadId);
