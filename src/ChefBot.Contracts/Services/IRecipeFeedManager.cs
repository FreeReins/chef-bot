using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// Recipe feeds: RSS and Atom feeds ChefBot reads every day, and the recipes they link to, which wait as staged
/// recipes until someone adds them to the library or dismisses them. Pages that aren't recipes are passed over.
/// </summary>
public interface IRecipeFeedManager
{
    /// <summary>Every recipe feed, oldest first, with what its last check found.</summary>
    Task<IReadOnlyList<RecipeFeedResponse>> ListFeedsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Adds a feed after reading it once to check it is one, and queues its first check, which stages the recipes it
    /// links to. Only public internet addresses are read.
    /// </summary>
    /// <exception cref="RuleViolationException">The address isn't a web address, or isn't an RSS or Atom feed.</exception>
    /// <exception cref="ConflictException">That feed is already added.</exception>
    /// <exception cref="RecipeSourceException">The feed couldn't be downloaded.</exception>
    Task<RecipeFeedResponse> AddFeedAsync(RecipeFeedRequest request, CancellationToken cancellationToken);

    /// <summary>Removes a feed, and the recipes it staged that are still waiting. Recipes already added stay.</summary>
    /// <exception cref="NotFoundException">There is no such feed.</exception>
    Task RemoveFeedAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Queues a check of every feed now. What they find appears as it is ready.</summary>
    Task CheckFeedsNowAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Checks every feed whose daily check is due or was missed, and schedules the others' checks again. Sent at
    /// startup (<see cref="CheckRecipeFeeds"/>).
    /// </summary>
    Task CheckDueFeedsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Reads a feed and stages the recipes on the pages it links to that haven't been seen before, then schedules its
    /// next check a day later. A feed or page that can't be read is noted on the feed, not thrown, so it is safe to
    /// run twice: the second run finds nothing new.
    /// </summary>
    /// <returns>What the check found, as shown on the feed; null when the feed is gone or a newer check is due.</returns>
    Task<string?> CheckFeedAsync(CheckRecipeFeed command, CancellationToken cancellationToken);

    /// <summary>The recipes the feeds found that are waiting to be added or dismissed, newest first.</summary>
    Task<IReadOnlyList<StagedRecipeResponse>> ListStagedAsync(CancellationToken cancellationToken);

    /// <summary>Adds a staged recipe to the library, as a web import would, and queues its photos for download.</summary>
    /// <exception cref="NotFoundException">There is no such staged recipe, or it was already added or dismissed.</exception>
    /// <exception cref="ConflictException">Its page, or a recipe with the same name, is already in the library.</exception>
    Task<RecipeResponse> AddStagedAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Sets a staged recipe aside, so the feed doesn't offer it again.</summary>
    /// <exception cref="NotFoundException">There is no such staged recipe, or it was already added or dismissed.</exception>
    Task DismissStagedAsync(Guid id, CancellationToken cancellationToken);
}
