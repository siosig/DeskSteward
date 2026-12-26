using WindowsMetrics.Models.Ime;

namespace WindowsMetrics.Services.Abstractions.Ime;

public interface IPixelImeDetector
{
    bool? DetectImeStateTimed(LanguageType language);

    void ReleaseResources();
}
