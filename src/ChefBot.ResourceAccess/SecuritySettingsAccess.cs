using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="ISecuritySettingsAccess"/>
internal sealed class SecuritySettingsAccess(ChefBotDbContext db) : ISecuritySettingsAccess
{
    public async Task<SecuritySettings> GetSecurityAsync(CancellationToken cancellationToken) =>
        await SettingsRows.FindAsync<SecuritySettingsEntity>(db, cancellationToken) is { } row
            ? new SecuritySettings
            {
                MaxFailedSignIns = row.MaxFailedSignIns,
                LockoutMinutes = row.LockoutMinutes,
                RequireHttps = row.RequireHttps,
                IsSaved = true,
            }
            : new SecuritySettings();

    public Task SaveSecurityAsync(SecuritySettings settings, CancellationToken cancellationToken) =>
        SettingsRows.SaveAsync(db, new SecuritySettingsEntity
        {
            MaxFailedSignIns = settings.MaxFailedSignIns,
            LockoutMinutes = settings.LockoutMinutes,
            RequireHttps = settings.RequireHttps,
        }, cancellationToken);
}
