using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IAdvancedSettingsAccess"/>
internal sealed class AdvancedSettingsAccess(ChefBotDbContext db) : IAdvancedSettingsAccess
{
    public async Task<AdvancedSettings> GetAdvancedAsync(CancellationToken cancellationToken) =>
        await db.FindSettingsRowAsync<AdvancedSettingsEntity>(cancellationToken) is { } row
            ? row.ToContract()
            : new AdvancedSettings();

    public Task SaveAdvancedAsync(AdvancedSettings settings, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(settings.ToEntity(), cancellationToken);
}
