using ChefBot.Contracts.Messages;
using ChefBot.Recipes.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Recipes.Mapping;

/// <summary>
/// Loads what recipe responses show besides the recipe itself (who has each as a favourite, its rating, waiting AI
/// suggestions and cookbook names) through the accessors a manager passes in, for every recipe shown at once. The
/// recipe, import and journal managers all answer with recipes.
/// </summary>
internal static class RecipeViews
{
    /// <summary>Loads the favourites of <paramref name="shown"/> at once, and returns who has each one.</summary>
    public static async Task<Func<Recipe, IReadOnlyList<FavouriteResponse>>> FavouredByAsync(
        this IFavouriteAccess favourites, IReadOnlyCollection<Recipe> shown, CancellationToken cancellationToken)
    {
        var byRecipe = (await favourites.ListForRecipesAsync(shown.Select(recipe => recipe.Id).ToList(), cancellationToken))
            .ToLookup(favourite => favourite.RecipeId, favourite => new FavouriteResponse(favourite.UserId, favourite.UserName));
        return recipe => byRecipe[recipe.Id].ToList();
    }

    /// <summary>Loads the ratings of <paramref name="shown"/> at once, and returns each one's, or null when it has no reviews.</summary>
    public static async Task<Func<Recipe, RecipeRating?>> RatedAsync(
        this IReviewAccess reviews, IReadOnlyCollection<Recipe> shown, CancellationToken cancellationToken)
    {
        var tallies = await reviews.TallyAsync(shown.Select(recipe => recipe.Id).ToList(), cancellationToken);
        return recipe => tallies.TryGetValue(recipe.Id, out var tally) ? tally.ToRating() : null;
    }

    /// <summary>Whether each of the recipes has suggestions waiting for how it is now.</summary>
    public static async Task<Func<Recipe, bool>> SuggestedAsync(
        this IRecipeSuggestionAccess suggestions, IReadOnlyCollection<Recipe> shown, CancellationToken cancellationToken)
    {
        var waiting = (await suggestions.ListForRecipesAsync(shown.Select(recipe => recipe.Id).ToList(), cancellationToken))
            .Where(suggestion => suggestion.Status == RecipeSuggestionStatus.Waiting)
            .ToDictionary(suggestion => suggestion.RecipeId, suggestion => suggestion.BasedOn);
        return recipe => waiting.TryGetValue(recipe.Id, out var basedOn) && basedOn == recipe.SuggestionFingerprint();
    }

    /// <summary>Every cookbook's name, by id, to name the cookbooks recipes are in.</summary>
    public static async Task<IReadOnlyDictionary<Guid, string>> CookbookNamesAsync(
        this ICookbookAccess cookbooks, CancellationToken cancellationToken) =>
        (await cookbooks.ListAsync(cancellationToken)).ToDictionary(cookbook => cookbook.Id, cookbook => cookbook.Name);

    /// <summary>
    /// A recipe in full, with who has it as a favourite, how it is rated, what it is missing (<paramref name="issues"/>)
    /// and whether suggestions are waiting.
    /// </summary>
    public static async Task<RecipeResponse> ResponseAsync(
        this Recipe recipe,
        IReadOnlyList<RecipeIssue> issues,
        IFavouriteAccess favourites,
        IReviewAccess reviews,
        IRecipeSuggestionAccess suggestions,
        ICookbookAccess cookbooks,
        CancellationToken cancellationToken) => recipe.ToResponse(
        (await favourites.FavouredByAsync([recipe], cancellationToken))(recipe),
        (await reviews.RatedAsync([recipe], cancellationToken))(recipe),
        issues,
        (await suggestions.SuggestedAsync([recipe], cancellationToken))(recipe),
        await cookbooks.CookbookNamesAsync(cancellationToken));
}
