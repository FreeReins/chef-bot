using ChefBot.Core.Managers.Contracts;
using ChefBot.Core.Managers.Contracts.Messages;
using ChefBot.Core.Managers.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>Makes the backup an admin asked for with Back up now, away from their request.</summary>
[StickyHandler(MessageQueues.Maintenance)]
public static class RunBackupHandler
{
    public static async Task Handle(RunBackup command, IMaintenanceManager maintenance, ILogger<RunBackup> logger, CancellationToken cancellationToken)
    {
        try
        {
            if (await maintenance.BackUpNowAsync(command, cancellationToken) is { } backup)
            {
                logger.LogInformation("Backup written: {Name}", backup.Name);
            }
        }
        catch (ChefBotException exception)
        {
            // Already recorded where an admin can see it, and announced to the open pages.
            logger.LogWarning("The backup asked for had a problem: {Reason}", exception.Message);
        }
    }
}
