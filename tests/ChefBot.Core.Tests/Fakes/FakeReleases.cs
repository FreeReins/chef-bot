using ChefBot.Contracts;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Fakes;

/// <summary>GitHub's releases, as far as the update check goes: the latest one, none, or a failure.</summary>
internal sealed class FakeReleases : IReleaseAccess
{
    public string RunningVersion { get; set; } = "1.4.0";

    public Release? Latest { get; set; }

    /// <summary>Thrown instead of answering, as when GitHub can't be reached.</summary>
    public ReleaseCheckException? Failure { get; set; }

    public int Checks { get; private set; }

    public Task<Release?> GetLatestAsync(CancellationToken cancellationToken)
    {
        Checks++;
        if (Failure is not null)
        {
            throw Failure;
        }

        return Task.FromResult(Latest);
    }
}
