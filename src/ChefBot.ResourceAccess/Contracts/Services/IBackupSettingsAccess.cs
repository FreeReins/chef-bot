using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>When backups are made and how many are kept. Defaults are returned when none are saved yet.</summary>
public interface IBackupSettingsAccess
{
    Task<BackupSettings> GetBackupsAsync(CancellationToken cancellationToken);

    Task SaveBackupsAsync(BackupSettings settings, CancellationToken cancellationToken);
}
