using ChefBot.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>How the Windows updater's last update went, as it wrote it down.</summary>
/// <param name="State">Where it got to.</param>
/// <param name="Version">The version it was installing; null when it failed before finding out.</param>
/// <param name="Message">What happened.</param>
/// <param name="At">When it got there.</param>
public sealed record UpdateInstall(UpdateInstallState State, string? Version, string Message, DateTimeOffset At);
