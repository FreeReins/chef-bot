using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;

namespace ChefBot.Api.Endpoints;

/// <summary>
/// Recipe feeds: RSS and Atom feeds read every day, set up by an admin. The recipes they find wait as staged recipes,
/// which anyone signed in can add to the library or dismiss.
/// </summary>
public static class RecipeFeedEndpoints
{
    /// <summary>Every recipe feed, oldest first, with what its last check found and how many recipes are waiting from it.</summary>
    [WolverineGet("/api/recipe-feeds")]
    [Authorize(Policy = Sessions.AdminPolicy)]
    public static Task<IReadOnlyList<RecipeFeedResponse>> List([FromServices] IRecipeFeedManager feeds, CancellationToken cancellationToken) =>
        feeds.ListFeedsAsync(cancellationToken);

    /// <summary>
    /// Adds a feed, <c>{"url": "https://example.com/feed"}</c>, after reading it once, and starts its first check in the
    /// background. Answers 400 when the address isn't an RSS or Atom feed, 409 when it is already added, and 502 when
    /// it can't be downloaded.
    /// </summary>
    [WolverinePost("/api/recipe-feeds")]
    [Authorize(Policy = Sessions.AdminPolicy)]
    public static Task<RecipeFeedResponse> Add(RecipeFeedRequest request, [FromServices] IRecipeFeedManager feeds, CancellationToken cancellationToken) =>
        feeds.AddFeedAsync(request, cancellationToken);

    /// <summary>Removes a feed and the recipes from it still waiting. Recipes already added stay in the library.</summary>
    [WolverineDelete("/api/recipe-feeds/{id}")]
    [Authorize(Policy = Sessions.AdminPolicy)]
    public static async Task<IResult> Remove(Guid id, [FromServices] IRecipeFeedManager feeds, CancellationToken cancellationToken)
    {
        await feeds.RemoveFeedAsync(id, cancellationToken);
        return Results.NoContent();
    }

    /// <summary>Starts a check of every feed in the background. Answers 202; new recipes appear as they are found.</summary>
    [WolverinePost("/api/recipe-feeds/check")]
    [Authorize(Policy = Sessions.AdminPolicy)]
    public static async Task<IResult> Check([FromServices] IRecipeFeedManager feeds, CancellationToken cancellationToken)
    {
        await feeds.CheckFeedsNowAsync(cancellationToken);
        return Results.Accepted();
    }

    /// <summary>The recipes the feeds found that are waiting to be added or dismissed, newest first.</summary>
    [WolverineGet("/api/recipes/staged")]
    public static Task<IReadOnlyList<StagedRecipeResponse>> Staged([FromServices] IRecipeFeedManager feeds, CancellationToken cancellationToken) =>
        feeds.ListStagedAsync(cancellationToken);

    /// <summary>
    /// Adds a staged recipe to the library and returns it; its photos download in the background. Answers 404 when it
    /// was already added or dismissed, and 409 when its page or name is already in the library.
    /// </summary>
    [WolverinePost("/api/recipes/staged/{id}/add")]
    public static Task<RecipeResponse> AddStaged(Guid id, [FromServices] IRecipeFeedManager feeds, CancellationToken cancellationToken) =>
        feeds.AddStagedAsync(id, cancellationToken);

    /// <summary>Sets a staged recipe aside; its feed won't offer it again.</summary>
    [WolverineDelete("/api/recipes/staged/{id}")]
    public static async Task<IResult> Dismiss(Guid id, [FromServices] IRecipeFeedManager feeds, CancellationToken cancellationToken)
    {
        await feeds.DismissStagedAsync(id, cancellationToken);
        return Results.NoContent();
    }
}
