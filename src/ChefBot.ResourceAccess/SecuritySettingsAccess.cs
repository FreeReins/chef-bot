using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="ISecuritySettingsAccess"/>
internal sealed class SecuritySettingsAccess(ChefBotDbContext db) : ISecuritySettingsAccess
{
    public async Task<SecuritySettings> GetSecurityAsync(CancellationToken cancellationToken) =>
        await db.FindSettingsRowAsync<SecuritySettingsEntity>(cancellationToken) is { } row
            ? row.ToContract()
            : new SecuritySettings();

    public Task SaveSecurityAsync(SecuritySettings settings, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(settings.ToEntity(), cancellationToken);
}
