using WindowsMetrics.Models.Features;

namespace WindowsMetrics.Services.Abstractions.Features;

public interface IFeatureSettingsStore
{
    FeatureSettings Load();

    bool Save(FeatureSettings settings);
}
