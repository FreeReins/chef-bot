using ChefBot.Contracts;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Fakes;

/// <summary>The Windows updater: there or not, how its last update went, and how often it was asked.</summary>
internal sealed class FakeUpdater : IUpdaterAccess
{
    public bool CanInstall { get; set; }

    public UpdateInstall? Last { get; set; }

    public int Requests { get; private set; }

    public UpdateInstall? LastInstall() => Last;

    public void RequestInstall()
    {
        if (!CanInstall)
        {
            throw new UpdateException("No updater.");
        }

        Requests++;
    }

    /// <summary>Returns at once, as if the updater had just written down how it was going.</summary>
    public Task WaitForChangeAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
