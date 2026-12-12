namespace ChefBot.Contracts.Messages;

/// <summary>A recipe feed ChefBot reads every day.</summary>
/// <param name="Id">The feed's id.</param>
/// <param name="Url">The feed's address.</param>
/// <param name="Title">The feed's own name for itself; null until it has been read.</param>
/// <param name="CheckedAt">When it was last read; null until the first check is done.</param>
/// <param name="LastResult">What the last check found, or what went wrong.</param>
/// <param name="Waiting">How many recipes it found are waiting to be added or dismissed.</param>
public sealed record RecipeFeedResponse(
    Guid Id,
    string Url,
    string? Title,
    DateTimeOffset? CheckedAt,
    string? LastResult,
    int Waiting);
