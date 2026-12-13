using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>The version of ChefBot that is running, and the releases published on GitHub.</summary>
public interface IReleaseAccess
{
    /// <summary>The running version, such as 1.4.0, without build metadata; 0.0.0-dev outside a release build.</summary>
    string RunningVersion { get; }

    /// <summary>The latest published release, leaving out drafts and pre-releases; null when there is none yet.</summary>
    /// <exception cref="ChefBot.Contracts.ReleaseCheckException">GitHub couldn't be reached, refused, or answered with something unexpected.</exception>
    Task<Release?> GetLatestAsync(CancellationToken cancellationToken);
}
