using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// Backups of all of ChefBot's data, the optional features, the advanced planning settings, the AI models ChefBot may use,
/// and which version of ChefBot is running.
/// </summary>
public interface IMaintenanceManager
{
    /// <summary>Which optional features are on. All of them are until someone turns one off.</summary>
    Task<FeaturesResponse> GetFeaturesAsync(CancellationToken cancellationToken);

    /// <summary>Turns features on or off for the household. One the request leaves out stays as it is.</summary>
    Task<FeaturesResponse> SaveFeaturesAsync(FeaturesRequest request, CancellationToken cancellationToken);

    /// <summary>How plans weigh repeats, expiring food and perishables, and the words that sort imported recipes.</summary>
    Task<AdvancedSettingsResponse> GetAdvancedSettingsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves the advanced settings; anything left out goes back to its default. New course words apply to recipes
    /// imported afterwards. Publishes <see cref="PlanningSettingsChanged"/> so open plans follow.
    /// </summary>
    Task<AdvancedSettingsResponse> SaveAdvancedSettingsAsync(AdvancedSettingsRequest request, CancellationToken cancellationToken);

    Task<BackupsResponse> GetBackupsAsync(CancellationToken cancellationToken);

    /// <summary>Saves when backups run and how many are kept.</summary>
    Task<BackupsResponse> UpdateBackupSettingsAsync(BackupSettingsRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Asks for a backup now, made in the background by <see cref="BackUpNowAsync"/>, and returns the backups as they
    /// are. <see cref="BackupFinished"/> says when the new one is done.
    /// </summary>
    Task<BackupsResponse> RunBackupAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Makes the backup an admin asked for, then deletes the ones that fall outside the retention rules. Null, doing
    /// nothing, when a backup finished since it was asked for.
    /// </summary>
    Task<BackupFile?> BackUpNowAsync(RunBackup command, CancellationToken cancellationToken);

    /// <summary>
    /// Runs the daily backup if it is switched on, its time has come and it hasn't run yet today (null when not due),
    /// then schedules the next check. A check that isn't the one saved as due does nothing.
    /// </summary>
    Task<BackupFile?> RunDueBackupAsync(RunDueBackup command, CancellationToken cancellationToken);

    /// <summary>Opens a backup file for download.</summary>
    Task<Stream> OpenBackupAsync(string name, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a backup file from elsewhere, compressed (.json.gz) or plain JSON, to the list, dated when it was made, so
    /// it can be checked and restored like the others. It follows the same retention rules. A file that can't be
    /// restored, or that holds no accounts, is turned away and nothing is kept.
    /// </summary>
    Task<BackupsResponse> ImportBackupAsync(Stream content, CancellationToken cancellationToken);

    /// <summary>Counts what a backup holds, so it can be checked before restoring it.</summary>
    Task<BackupSummary> GetBackupSummaryAsync(string name, CancellationToken cancellationToken);

    Task<BackupsResponse> DeleteBackupAsync(string name, CancellationToken cancellationToken);

    /// <summary>Replaces all of ChefBot's data with a backup. Everything saved since that backup is lost.</summary>
    Task RestoreBackupAsync(string name, CancellationToken cancellationToken);

    /// <summary>The AI models ChefBot may use, without their API keys, and which does each task.</summary>
    Task<AiSettingsResponse> GetAiSettingsAsync(CancellationToken cancellationToken);

    /// <summary>Makes the AI models exactly these, chooses the default and which model does each task.</summary>
    /// <exception cref="RuleViolationException">A model is missing something, or a task names a model that isn't there.</exception>
    Task<AiSettingsResponse> SaveAiSettingsAsync(AiSettingsRequest request, CancellationToken cancellationToken);

    /// <summary>Which AI features are ready to use, because a model is set up for them.</summary>
    Task<AiFeaturesResponse> GetAiFeaturesAsync(CancellationToken cancellationToken);

    /// <summary>Asks a saved model a short question, to check it can be reached and answers. Problems are returned, not thrown.</summary>
    /// <exception cref="NotFoundException">There is no saved model with that id.</exception>
    Task<AiModelTestResult> TestAiModelAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The version of ChefBot that is running, whether it can update itself, and how its last update went.</summary>
    VersionResponse GetVersion();

    /// <summary>
    /// Asks GitHub for ChefBot's latest release and compares it with the running version. Problems, such as no internet
    /// connection, are returned, not thrown.
    /// </summary>
    Task<UpdateCheckResponse> CheckForUpdateAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Checks the latest release is newer, then sends <see cref="InstallUpdate"/>, which backs up and asks the Windows
    /// updater to install it in the background (<see cref="InstallUpdateNowAsync"/>).
    /// </summary>
    /// <exception cref="RuleViolationException">ChefBot can't update itself (not the Windows installer's), or there's nothing newer.</exception>
    /// <exception cref="UpdateException">GitHub couldn't be asked for the latest release.</exception>
    Task<UpdateCheckResponse> InstallUpdateAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Makes a backup, then asks the Windows updater to install the release; the updater stops and restarts ChefBot.
    /// False, doing nothing, once that version is running.
    /// </summary>
    /// <exception cref="UpdateException">The updater couldn't be asked.</exception>
    Task<bool> InstallUpdateNowAsync(InstallUpdate command, CancellationToken cancellationToken);

    /// <summary>
    /// Waits for the Windows updater to write down how an update is going, then publishes
    /// <see cref="UpdateInstallChanged"/>. False straight away when there is no updater, so there's nothing to wait for.
    /// </summary>
    /// <exception cref="UpdateException">The updater's folder can't be watched.</exception>
    Task<bool> WaitForUpdateProgressAsync(CancellationToken cancellationToken);
}
