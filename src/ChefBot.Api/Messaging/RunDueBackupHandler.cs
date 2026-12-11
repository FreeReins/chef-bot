using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>Runs the daily backup when its time has come.</summary>
[StickyHandler(MessageQueues.Maintenance)]
public static class RunDueBackupHandler
{
    public static async Task Handle(RunDueBackup command, IMaintenanceManager maintenance, ILogger<RunDueBackup> logger, CancellationToken cancellationToken)
    {
        try
        {
            var backup = await maintenance.RunDueBackupAsync(command, cancellationToken);
            if (backup is not null)
            {
                logger.LogInformation("Backup written: {Name}", backup.Name);
            }
        }
        catch (ChefBotException exception)
        {
            // Already recorded where an admin can see it; the next check tries again tomorrow.
            logger.LogWarning("The scheduled backup had a problem: {Reason}", exception.Message);
        }
    }
}
