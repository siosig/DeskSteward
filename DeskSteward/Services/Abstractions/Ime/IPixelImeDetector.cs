using DeskSteward.Models.Ime;

namespace DeskSteward.Services.Abstractions.Ime;

public interface IPixelImeDetector
{
    bool? DetectImeStateTimed(LanguageType language);

    void ReleaseResources();
}
