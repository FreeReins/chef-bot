using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>Stored recipe feeds, and the pages each has linked to (<see cref="StagedRecipe"/>).</summary>
public interface IRecipeFeedAccess
{
    /// <summary>Every feed, oldest first.</summary>
    Task<List<RecipeFeed>> ListFeedsAsync(CancellationToken cancellationToken);

    Task<RecipeFeed?> FindFeedAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Adds the feed, or updates the stored one with the same id.</summary>
    Task SaveFeedAsync(RecipeFeed feed, CancellationToken cancellationToken);

    /// <summary>Removes the feed and everything it staged. Doing it twice changes nothing.</summary>
    Task RemoveFeedAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every page any feed has linked to, whatever became of it.</summary>
    Task<List<StagedRecipe>> ListStagedAsync(CancellationToken cancellationToken);

    /// <summary>The recipes waiting to be added or dismissed, newest first.</summary>
    Task<List<StagedRecipe>> ListWaitingAsync(CancellationToken cancellationToken);

    Task<StagedRecipe?> FindStagedAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Adds the staged recipe, or updates the stored one with the same id.</summary>
    Task SaveStagedAsync(StagedRecipe staged, CancellationToken cancellationToken);

    /// <summary>Forgets the staged recipes with these ids. Ids not stored are ignored.</summary>
    Task RemoveStagedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
