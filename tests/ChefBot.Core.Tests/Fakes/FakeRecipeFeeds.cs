using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Fakes;

internal sealed class FakeRecipeFeeds : IRecipeFeedAccess
{
    public List<RecipeFeed> Feeds { get; } = [];

    public List<StagedRecipe> Rows { get; } = [];

    public Task<List<RecipeFeed>> ListFeedsAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Feeds.OrderBy(feed => feed.AddedAt).ThenBy(feed => feed.Id).Select(Copies.Of).ToList());

    public Task<RecipeFeed?> FindFeedAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Feeds.FirstOrDefault(feed => feed.Id == id) is { } feed ? Copies.Of(feed) : null);

    public Task SaveFeedAsync(RecipeFeed feed, CancellationToken cancellationToken)
    {
        Feeds.RemoveAll(row => row.Id == feed.Id);
        Feeds.Add(Copies.Of(feed));
        return Task.CompletedTask;
    }

    public Task RemoveFeedAsync(Guid id, CancellationToken cancellationToken)
    {
        Feeds.RemoveAll(feed => feed.Id == id);
        Rows.RemoveAll(staged => staged.FeedId == id);
        return Task.CompletedTask;
    }

    public Task<List<StagedRecipe>> ListStagedAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Rows.Select(Copies.Of).ToList());

    public Task<List<StagedRecipe>> ListWaitingAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Rows
            .Where(staged => staged.Status == StagedRecipeStatus.Waiting)
            .OrderByDescending(staged => staged.FoundAt)
            .ThenBy(staged => staged.Id)
            .Select(Copies.Of)
            .ToList());

    public Task<StagedRecipe?> FindStagedAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.FirstOrDefault(staged => staged.Id == id) is { } staged ? Copies.Of(staged) : null);

    public Task SaveStagedAsync(StagedRecipe staged, CancellationToken cancellationToken)
    {
        Rows.RemoveAll(row => row.Id == staged.Id);
        Rows.Add(Copies.Of(staged));
        return Task.CompletedTask;
    }

    public Task RemoveStagedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        Rows.RemoveAll(staged => ids.Contains(staged.Id));
        return Task.CompletedTask;
    }
}
