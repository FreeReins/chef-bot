namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>
/// An RSS or Atom feed ChefBot reads every day for new recipes. What it finds waits as a <see cref="StagedRecipe"/>
/// until someone adds it to the library or dismisses it.
/// </summary>
public sealed class RecipeFeed
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>The feed's address.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>The feed's own name for itself, once it has been read.</summary>
    public string? Title { get; set; }

    public DateTimeOffset AddedAt { get; set; }

    /// <summary>When it was last read; null until the first check.</summary>
    public DateTimeOffset? CheckedAt { get; set; }

    /// <summary>What the last check found, or what went wrong, in a sentence or two.</summary>
    public string? LastResult { get; set; }

    /// <summary>
    /// When the next daily check is scheduled. Only the check scheduled for this time is acted on, so a restart or a
    /// Check now that schedules a new one leaves the old one to do nothing.
    /// </summary>
    public DateTimeOffset? DueAt { get; set; }
}
