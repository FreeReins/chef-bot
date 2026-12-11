using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IBackupSettingsAccess"/>
internal sealed class BackupSettingsAccess(ChefBotDbContext db) : IBackupSettingsAccess
{
    public async Task<BackupSettings> GetBackupsAsync(CancellationToken cancellationToken) =>
        await db.FindSettingsRowAsync<BackupSettingsEntity>(cancellationToken) is { } row
            ? row.ToContract()
            : new BackupSettings();

    public Task SaveBackupsAsync(BackupSettings settings, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(settings.ToEntity(), cancellationToken);
}
