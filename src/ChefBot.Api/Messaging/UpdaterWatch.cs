using ChefBot.Contracts;
using ChefBot.Contracts.Services;

namespace ChefBot.Api.Messaging;

/// <summary>
/// While ChefBot runs as the Windows installer's service, waits for its updater to write down how an update is going,
/// so open pages hear of it at once, a failure included. Does nothing anywhere else.
/// </summary>
internal sealed class UpdaterWatch(IServiceProvider services, ILogger<UpdaterWatch> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await using var scope = services.CreateAsyncScope();
                if (!await scope.ServiceProvider.GetRequiredService<IMaintenanceManager>().WaitForUpdateProgressAsync(stoppingToken))
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // ChefBot is stopping, perhaps for the update itself.
        }
        catch (UpdateException exception)
        {
            logger.LogWarning("Open pages won't hear how updates go until ChefBot restarts: {Reason}", exception.Message);
        }
    }
}
