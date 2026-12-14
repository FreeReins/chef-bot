using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>Event: the Windows updater wrote down how its update is going, so open pages load the version again.</summary>
[MessageIdentity("chefbot.update-install-changed.v1")]
public sealed record UpdateInstallChanged;
