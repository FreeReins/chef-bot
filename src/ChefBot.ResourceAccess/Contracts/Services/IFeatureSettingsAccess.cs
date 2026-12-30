using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>Which optional features are on. Everything is on when nothing is saved yet.</summary>
public interface IFeatureSettingsAccess
{
    Task<FeatureSettings> GetFeaturesAsync(CancellationToken cancellationToken);

    Task SaveFeaturesAsync(FeatureSettings settings, CancellationToken cancellationToken);
}
