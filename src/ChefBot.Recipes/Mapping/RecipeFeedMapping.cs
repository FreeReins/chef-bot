using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Recipes.Mapping;

/// <summary>Recipe feeds and the recipes they staged, as the API shows them.</summary>
internal static class RecipeFeedMapping
{
    /// <param name="feed">The feed.</param>
    /// <param name="waiting">How many recipes it staged are waiting.</param>
    public static RecipeFeedResponse ToResponse(this RecipeFeed feed, int waiting) =>
        new(feed.Id, feed.Url, feed.Title, feed.CheckedAt, feed.LastResult, waiting);

    /// <param name="staged">The staged recipe.</param>
    /// <param name="recipe">The recipe the feed found on its page.</param>
    /// <param name="feed">The feed that found it, when it is still there.</param>
    public static StagedRecipeResponse ToResponse(this StagedRecipe staged, RecipeText recipe, RecipeFeed? feed) => new(
        staged.Id,
        staged.FeedId,
        feed?.Title ?? feed?.Url ?? string.Empty,
        recipe.Name,
        recipe.Course,
        recipe.Description,
        staged.PageUrl,
        recipe.TotalMinutes ?? (recipe.PrepMinutes is null && recipe.CookMinutes is null ? null : (recipe.PrepMinutes ?? 0) + (recipe.CookMinutes ?? 0)),
        recipe.Servings,
        recipe.Ingredients,
        staged.FoundAt);
}
