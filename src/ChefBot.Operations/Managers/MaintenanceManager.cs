using System.Text.Json;
using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Engines;
using ChefBot.Operations.Engines;
using ChefBot.Operations.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Operations.Managers;

/// <inheritdoc cref="IMaintenanceManager"/>
internal sealed class MaintenanceManager(
    IBackupSettingsAccess backupSettings,
    IAiSettingsAccess aiSettings,
    IAdvancedSettingsAccess advancedSettings,
    IAiAccess ai,
    IBackupAccess backups,
    IMessageAccess messages,
    NotificationEngine notifications,
    OperationsValidationEngine operationsValidation,
    AiModelEngine aiModels,
    TimeProvider clock) : IMaintenanceManager
{
    // ---------- advanced settings ----------

    public async Task<AdvancedSettingsResponse> GetAdvancedSettingsAsync(CancellationToken cancellationToken) =>
        (await advancedSettings.GetAdvancedAsync(cancellationToken)).ToResponse();

    public async Task<AdvancedSettingsResponse> SaveAdvancedSettingsAsync(AdvancedSettingsRequest request, CancellationToken cancellationToken)
    {
        var fresh = OperationsValidationEngine.Advanced(request);
        await advancedSettings.SaveAdvancedAsync(fresh, cancellationToken);
        await messages.CommitAsync(cancellationToken, new PlanningSettingsChanged());
        fresh.IsSaved = true;
        return fresh.ToResponse();
    }

    // ---------- backups ----------

    public Task<BackupsResponse> GetBackupsAsync(CancellationToken cancellationToken) => DescribeBackupsAsync(cancellationToken);

    public async Task<BackupsResponse> UpdateBackupSettingsAsync(BackupSettingsRequest request, CancellationToken cancellationToken)
    {
        OperationsValidationEngine.BackupLimits(request.KeepCount, request.KeepDays);
        var time = ValidationEngine.TimeOfDay(request.Time);

        var current = await backupSettings.GetBackupsAsync(cancellationToken);
        current.Enabled = request.Enabled;
        current.Time = time;
        current.KeepCount = request.KeepCount;
        current.KeepDays = request.KeepDays;
        await ScheduleBackupAsync(current);
        await backupSettings.SaveBackupsAsync(current, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return await DescribeBackupsAsync(cancellationToken);
    }

    public async Task<BackupsResponse> RunBackupAsync(CancellationToken cancellationToken)
    {
        await messages.CommitAsync(cancellationToken, new RunBackup(clock.GetUtcNow()));
        return await DescribeBackupsAsync(cancellationToken);
    }

    public async Task<BackupFile?> BackUpNowAsync(RunBackup command, CancellationToken cancellationToken)
    {
        // A press while another backup runs waits for it here, then finds itself covered.
        using var hold = await backups.HoldAsync(cancellationToken);
        if (backups.List().Any(file => file.CreatedAt >= command.RequestedAt))
        {
            return null; // already covered: a second press, or the command handled again
        }

        return (await BackUpAsync(cancellationToken)).ToResponse();
    }

    public async Task<BackupFile?> RunDueBackupAsync(RunDueBackup command, CancellationToken cancellationToken)
    {
        using var hold = await backups.HoldAsync(cancellationToken);
        var current = await backupSettings.GetBackupsAsync(cancellationToken);
        if (command.DueAt is not null && command.DueAt != current.DueAt)
        {
            return null; // a newer check was scheduled, after a settings change or a restart
        }

        try
        {
            if (!current.Enabled || !current.Time.IsDailyRunDue(current.LastRunOn, clock.GetLocalNow()))
            {
                return null;
            }

            return (await BackUpAsync(cancellationToken)).ToResponse();
        }
        finally
        {
            // Even after a failed backup, so tomorrow's still happens. Read again: the backup saved its outcome.
            var after = await backupSettings.GetBackupsAsync(cancellationToken);
            await ScheduleBackupAsync(after);
            await backupSettings.SaveBackupsAsync(after, cancellationToken);
            await messages.CommitAsync(cancellationToken);
        }
    }

    public Task<Stream> OpenBackupAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(backups.OpenRead(operationsValidation.ExistingBackup(name)));

    public async Task<BackupSummary> GetBackupSummaryAsync(string name, CancellationToken cancellationToken)
    {
        var file = operationsValidation.ExistingBackup(name);
        try
        {
            return (await backups.CountAsync(file, cancellationToken)).ToResponse();
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            throw Rule.Violation("This backup couldn't be read. It may be damaged: download it to check, or delete it.");
        }
    }

    public async Task<BackupsResponse> ImportBackupAsync(Stream content, CancellationToken cancellationToken)
    {
        ReceivedBackup received;
        try
        {
            received = await backups.ReceiveAsync(content, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            throw Rule.Violation(
                "That file isn't a ChefBot backup, or it is damaged. Choose a chefbot-backup file downloaded from Settings, Backups.");
        }

        try
        {
            var createdAt = received.CreatedAt ?? clock.GetUtcNow();
            var name = operationsValidation.ImportedBackupName(received, notifications.BackupName(TimeZoneInfo.ConvertTime(createdAt, clock.LocalTimeZone)));
            backups.Keep(received.TemporaryName, name, createdAt);
        }
        finally
        {
            backups.Discard(received.TemporaryName); // nothing left once kept
        }

        return await DescribeBackupsAsync(cancellationToken);
    }

    public async Task<BackupsResponse> DeleteBackupAsync(string name, CancellationToken cancellationToken)
    {
        backups.Delete(operationsValidation.ExistingBackup(name));
        return await DescribeBackupsAsync(cancellationToken);
    }

    public async Task RestoreBackupAsync(string name, CancellationToken cancellationToken)
    {
        var file = operationsValidation.ExistingBackup(name);
        try
        {
            await backups.RestoreAsync(file, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            throw Rule.Violation("This backup couldn't be read, so nothing was changed. It may be damaged: download it to check, or restore another.");
        }
    }

    // ---------- AI models ----------

    public async Task<AiSettingsResponse> GetAiSettingsAsync(CancellationToken cancellationToken) =>
        (await aiSettings.GetAiAsync(cancellationToken)).ToResponse();

    public async Task<AiSettingsResponse> SaveAiSettingsAsync(AiSettingsRequest request, CancellationToken cancellationToken)
    {
        var current = await aiSettings.GetAiAsync(cancellationToken);
        var fresh = OperationsValidationEngine.Ai(request, current).ToAiSettings(current);

        await aiSettings.SaveAiAsync(fresh, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return fresh.ToResponse();
    }

    public async Task<AiFeaturesResponse> GetAiFeaturesAsync(CancellationToken cancellationToken)
    {
        var current = await aiSettings.GetAiAsync(cancellationToken);
        return new AiFeaturesResponse(
            aiModels.ModelOrNull(AiTask.RecipeFromPhoto, current) is not null,
            aiModels.ModelOrNull(AiTask.RecipeDetails, current) is not null);
    }

    public async Task<AiModelTestResult> TestAiModelAsync(Guid id, CancellationToken cancellationToken)
    {
        var model = OperationsValidationEngine.AiModel(await aiSettings.GetAiAsync(cancellationToken), id);
        try
        {
            await ai.AskAsync(model, aiModels.ConnectionCheck(), cancellationToken);
            return new AiModelTestResult(true);
        }
        catch (AiUnavailableException exception)
        {
            return new AiModelTestResult(false, exception.Message);
        }
    }

    /// <summary>
    /// Schedules the next backup check, replacing any scheduled before; none while backups are off. Saved with
    /// <paramref name="current"/> by the caller's commit.
    /// </summary>
    private async Task ScheduleBackupAsync(BackupSettings current)
    {
        current.DueAt = null;
        if (current.Enabled)
        {
            current.DueAt = current.Time.NextDailyCheck(current.LastRunOn, clock.GetUtcNow(), clock.LocalTimeZone);
        }

        if (current.DueAt is { } due)
        {
            await messages.ScheduleAsync(new RunDueBackup(due), due);
        }
    }

    /// <summary>
    /// Makes a backup now, then deletes the ones that fall outside the retention rules. The outcome is saved either
    /// way. Only while holding <see cref="IBackupAccess.HoldAsync"/>, so backups never overlap.
    /// </summary>
    private async Task<StoredBackup> BackUpAsync(CancellationToken cancellationToken)
    {
        var current = await backupSettings.GetBackupsAsync(cancellationToken);
        var now = clock.GetLocalNow();
        current.LastRunOn = DateOnly.FromDateTime(now.DateTime);
        var succeeded = false;

        try
        {
            var file = await backups.CreateAsync(notifications.BackupName(now), cancellationToken);
            var expired = notifications.ExpiredBackups(backups.List(), current, now);
            foreach (var old in expired)
            {
                backups.Delete(old.Name);
            }

            current.LastResult = $"Backed up on {now:yyyy-MM-dd HH:mm}. Removed {expired.Count} old backups.";
            succeeded = true;
            return file;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            current.LastResult = $"The backup on {now:yyyy-MM-dd HH:mm} failed: {exception.Message}";
            throw Rule.Violation($"The backup couldn't be written: {exception.Message}");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Such as the database failing part way. Recorded, so the last success isn't shown as the latest outcome,
            // then left to the message bus's error policy.
            current.LastResult = $"The backup on {now:yyyy-MM-dd HH:mm} failed: {exception.Message} Press Back up now to try again.";
            throw;
        }
        finally
        {
            await backupSettings.SaveBackupsAsync(current, cancellationToken);
            await messages.CommitAsync(cancellationToken, new BackupFinished(succeeded));
        }
    }

    private async Task<BackupsResponse> DescribeBackupsAsync(CancellationToken cancellationToken)
    {
        var current = await backupSettings.GetBackupsAsync(cancellationToken);
        var files = backups.List().OrderByDescending(file => file.CreatedAt).Select(file => file.ToResponse()).ToList();
        return new BackupsResponse(current.Enabled, current.Time, current.KeepCount, current.KeepDays, current.LastResult, files);
    }
}
