using DeskSteward.Models.Features;

namespace DeskSteward.Services.Abstractions.Features;

public interface IFeatureSettingsStore
{
    FeatureSettings Load();

    bool Save(FeatureSettings settings);
}
