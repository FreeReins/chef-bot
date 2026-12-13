namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>A published release of ChefBot.</summary>
/// <param name="Version">Its version, without the tag's leading v, such as 1.4.0.</param>
/// <param name="Page">Its page, with the release notes and downloads.</param>
/// <param name="PublishedAt">When it was published.</param>
public sealed record Release(string Version, Uri Page, DateTimeOffset PublishedAt);
