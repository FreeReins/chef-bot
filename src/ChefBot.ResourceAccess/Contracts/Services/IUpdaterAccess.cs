using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>
/// The updater the Windows installer adds (deploy/windows/update.ps1): a scheduled task, run as SYSTEM, that installs
/// ChefBot's latest release from GitHub. ChefBot itself can't install anything; it only asks.
/// </summary>
public interface IUpdaterAccess
{
    /// <summary>True when ChefBot runs as the Windows installer's service, so the updater is there to ask.</summary>
    bool CanInstall { get; }

    /// <summary>How the last update went; null when the updater has never run, or there is no updater.</summary>
    UpdateInstall? LastInstall();

    /// <summary>Asks the updater to install the latest release. It stops and restarts ChefBot to do so.</summary>
    /// <exception cref="ChefBot.Contracts.UpdateException">There is no updater, or Windows wouldn't pass the request on.</exception>
    void RequestInstall();

    /// <summary>Waits until the updater next writes down how an update is going.</summary>
    /// <exception cref="ChefBot.Contracts.UpdateException">There is no updater, or its folder can't be watched.</exception>
    Task WaitForChangeAsync(CancellationToken cancellationToken);
}
