namespace ChefBot.Contracts.Messages;

/// <summary>How the Windows updater's last update went.</summary>
/// <param name="State">Where it got to.</param>
/// <param name="Version">The version it was installing; null when it failed before finding out.</param>
/// <param name="Message">What happened, and what to do when it failed.</param>
/// <param name="At">When it got there.</param>
public sealed record UpdateInstallResponse(UpdateInstallState State, string? Version, string Message, DateTimeOffset At);
