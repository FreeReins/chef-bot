namespace ChefBot.Contracts.Messages;

/// <summary>Whether a newer version of ChefBot has been released.</summary>
/// <param name="Running">The version that is running.</param>
/// <param name="Status">How it compares with the latest release.</param>
/// <param name="Latest">The latest release's version, when it could be found out.</param>
/// <param name="ReleasePage">The latest release's page, with its notes and downloads.</param>
/// <param name="PublishedAt">When the latest release came out.</param>
/// <param name="Problem">Why the latest release couldn't be found out, when <paramref name="Status"/> is <see cref="UpdateStatus.Unknown"/>.</param>
public sealed record UpdateCheckResponse(
    string Running,
    UpdateStatus Status,
    string? Latest = null,
    Uri? ReleasePage = null,
    DateTimeOffset? PublishedAt = null,
    string? Problem = null);
