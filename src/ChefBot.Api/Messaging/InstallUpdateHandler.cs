using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>Backs up and asks the Windows updater for the release an admin chose, away from their request.</summary>
[StickyHandler(MessageQueues.Maintenance)]
public static class InstallUpdateHandler
{
    public static async Task Handle(InstallUpdate command, IMaintenanceManager maintenance, ILogger<InstallUpdate> logger, CancellationToken cancellationToken)
    {
        try
        {
            if (await maintenance.InstallUpdateNowAsync(command, cancellationToken))
            {
                logger.LogInformation("Backed up and asked the Windows updater for ChefBot {Version}. ChefBot restarts while it is installed.", command.Version);
            }
        }
        catch (ChefBotException exception)
        {
            // Such as the backup failing, which stops the update: a later press tries again.
            logger.LogError("ChefBot {Version} wasn't installed: {Reason}", command.Version, exception.Message);
        }
    }
}
