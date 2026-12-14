using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Command, sent when an admin presses Update in Settings → About: back up, then ask the Windows updater to install the
/// latest release. Once that version is running, handling it again does nothing.
/// </summary>
/// <param name="Version">The release the admin chose to install.</param>
/// <param name="RequestedAt">When they asked.</param>
[MessageIdentity("chefbot.install-update.v1")]
public sealed record InstallUpdate(string Version, DateTimeOffset RequestedAt);
