namespace ChefBot.Contracts.Messages;

/// <summary>The version of ChefBot that is running.</summary>
/// <param name="Running">Its version, such as 1.4.0; 0.0.0-dev for a build made outside a release.</param>
public sealed record VersionResponse(string Running);
