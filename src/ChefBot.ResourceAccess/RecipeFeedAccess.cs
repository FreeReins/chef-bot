using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IRecipeFeedAccess"/>
internal sealed class RecipeFeedAccess(ChefBotDbContext db) : IRecipeFeedAccess
{
    public async Task<List<RecipeFeed>> ListFeedsAsync(CancellationToken cancellationToken)
    {
        // Loading them tracks them, so one added or removed earlier in this request is seen.
        await db.RecipeFeeds.LoadAsync(cancellationToken);
        return db.RecipeFeeds.Local.OrderBy(feed => feed.AddedAt).ThenBy(feed => feed.Id).ToContractList();
    }

    public async Task<RecipeFeed?> FindFeedAsync(Guid id, CancellationToken cancellationToken) =>
        (await TrackedFeedAsync(id, cancellationToken))?.ToContract();

    public async Task SaveFeedAsync(RecipeFeed feed, CancellationToken cancellationToken)
    {
        var tracked = await TrackedFeedAsync(feed.Id, cancellationToken);
        if (tracked is null)
        {
            db.RecipeFeeds.Add(feed.ToEntity());
        }
        else
        {
            feed.ToEntity(tracked);
        }
    }

    public async Task RemoveFeedAsync(Guid id, CancellationToken cancellationToken)
    {
        var tracked = await TrackedFeedAsync(id, cancellationToken);
        if (tracked is null)
        {
            return;
        }

        await db.StagedRecipes.Where(staged => staged.FeedId == id).LoadAsync(cancellationToken);
        db.StagedRecipes.RemoveRange(db.StagedRecipes.Local.Where(staged => staged.FeedId == id).ToList());
        db.RecipeFeeds.Remove(tracked);
    }

    public async Task<List<StagedRecipe>> ListStagedAsync(CancellationToken cancellationToken)
    {
        await db.StagedRecipes.LoadAsync(cancellationToken);
        return db.StagedRecipes.Local.ToContractList();
    }

    public async Task<List<StagedRecipe>> ListWaitingAsync(CancellationToken cancellationToken) =>
        await db.StagedRecipes.AsNoTracking()
            .Where(staged => staged.Status == StagedRecipeStatus.Waiting)
            .OrderByDescending(staged => staged.FoundAt)
            .ThenBy(staged => staged.Id)
            .ProjectToContract()
            .ToListAsync(cancellationToken);

    public async Task<StagedRecipe?> FindStagedAsync(Guid id, CancellationToken cancellationToken) =>
        (await TrackedStagedAsync(id, cancellationToken))?.ToContract();

    public async Task SaveStagedAsync(StagedRecipe staged, CancellationToken cancellationToken)
    {
        var tracked = await TrackedStagedAsync(staged.Id, cancellationToken);
        if (tracked is null)
        {
            db.StagedRecipes.Add(staged.ToEntity());
        }
        else
        {
            staged.ToEntity(tracked);
        }
    }

    public async Task RemoveStagedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return;
        }

        await db.StagedRecipes.Where(staged => ids.Contains(staged.Id)).LoadAsync(cancellationToken);
        db.StagedRecipes.RemoveRange(db.StagedRecipes.Local.Where(staged => ids.Contains(staged.Id)).ToList());
    }

    private async Task<RecipeFeedEntity?> TrackedFeedAsync(Guid id, CancellationToken cancellationToken) =>
        db.RecipeFeeds.Local.FirstOrDefault(feed => feed.Id == id)
        ?? await db.RecipeFeeds.FirstOrDefaultAsync(feed => feed.Id == id, cancellationToken);

    private async Task<StagedRecipeEntity?> TrackedStagedAsync(Guid id, CancellationToken cancellationToken) =>
        db.StagedRecipes.Local.FirstOrDefault(staged => staged.Id == id)
        ?? await db.StagedRecipes.FirstOrDefaultAsync(staged => staged.Id == id, cancellationToken);
}
