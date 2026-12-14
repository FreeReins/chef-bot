namespace ChefBot.Contracts.Messages;

/// <summary>The version of ChefBot that is running, and whether it can update itself.</summary>
/// <param name="Running">Its version, such as 1.4.0; 0.0.0-dev for a build made outside a release.</param>
/// <param name="CanInstallUpdates">
/// True when ChefBot was installed with the Windows installer, which also installed its updater, so an admin can update
/// it from Settings → About. Container and portable installs are updated by hand.
/// </param>
/// <param name="LastInstall">How the updater's last update went; null when it has never run.</param>
public sealed record VersionResponse(string Running, bool CanInstallUpdates = false, UpdateInstallResponse? LastInstall = null);
