using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IFeatureSettingsAccess"/>
internal sealed class FeatureSettingsAccess(ChefBotDbContext db) : IFeatureSettingsAccess
{
    public async Task<FeatureSettings> GetFeaturesAsync(CancellationToken cancellationToken) =>
        await db.FindSettingsRowAsync<FeatureSettingsEntity>(cancellationToken) is { } row
            ? row.ToContract()
            : new FeatureSettings();

    public Task SaveFeaturesAsync(FeatureSettings settings, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(settings.ToEntity(), cancellationToken);
}
