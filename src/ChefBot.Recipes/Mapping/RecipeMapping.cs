using System.Globalization;
using ChefBot.Contracts.Messages;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Recipes.Mapping;

/// <summary>
/// Turns recipes, cookbooks and AI suggestions for recipes into responses, and recipe drafts to and from their text.
/// </summary>
internal static class RecipeMapping
{
    /// <param name="recipe">The recipe.</param>
    /// <param name="favouredBy">Who has it as a favourite.</param>
    /// <param name="rating">The average of its reviews, or null when it has none.</param>
    /// <param name="issues">What it is missing, from <see cref="RecipeHealthEngine.Issues"/>.</param>
    /// <param name="hasSuggestion">True when AI suggestions for it are waiting.</param>
    /// <param name="cookbookNames">Every cookbook's name, by id, to name the ones it is in.</param>
    public static RecipeResponse ToResponse(
        this Recipe recipe,
        IReadOnlyList<FavouriteResponse> favouredBy,
        RecipeRating? rating,
        IReadOnlyList<RecipeIssue> issues,
        bool hasSuggestion = false,
        IReadOnlyDictionary<Guid, string>? cookbookNames = null)
    {
        var ingredients = recipe.Ingredients.OrderBy(ingredient => ingredient.Position).ToList();
        return new(
            recipe.Id,
            recipe.Name,
            recipe.Course,
            recipe.IsSlowCooker,
            recipe.Servings,
            ingredients.Select(Written).ToList(),
            recipe.Description,
            recipe.Instructions.WithoutHeadings(),
            recipe.PrepMinutes,
            recipe.CookMinutes,
            recipe.TotalMinutes,
            recipe.SourceUrl,
            recipe.Author,
            recipe.YieldText,
            recipe.Notes,
            [.. recipe.Tags],
            recipe.Images
                .Where(image => image.IsStored)
                .OrderBy(image => image.Position)
                .Select(image => new RecipeImageResponse(image.Id, ImageUrl(recipe, image)))
                .ToList(),
            ingredients
                .Select(ingredient => new RecipeIngredientResponse(
                    Written(ingredient), ingredient.Quantity, ingredient.Unit, ingredient.DisplayName, ingredient.Note, ingredient.Section))
                .ToList(),
            recipe.Instructions.ReadSteps(ingredients.Select(ingredient => ingredient.DisplayName).ToList()),
            favouredBy,
            rating,
            hasSuggestion,
            issues,
            CookbooksOf(recipe, cookbookNames));
    }

    /// <param name="recipe">The recipe.</param>
    /// <param name="favouredBy">Who has it as a favourite.</param>
    /// <param name="rating">The average of its reviews, or null when it has none.</param>
    /// <param name="hasSuggestion">True when AI suggestions for it are waiting.</param>
    /// <param name="cookbookNames">Every cookbook's name, by id, to name the ones it is in.</param>
    public static RecipeSummaryResponse ToSummary(
        this Recipe recipe,
        IReadOnlyList<FavouriteResponse> favouredBy,
        RecipeRating? rating,
        bool hasSuggestion = false,
        IReadOnlyDictionary<Guid, string>? cookbookNames = null) => new(
        recipe.Id,
        recipe.Name,
        recipe.Course,
        recipe.IsSlowCooker,
        recipe.Ingredients.OrderBy(ingredient => ingredient.Position).Select(Written).ToList(),
        [.. recipe.Tags],
        recipe.Images.Where(image => image.IsStored).OrderBy(image => image.Position).Select(image => ImageUrl(recipe, image)).FirstOrDefault(),
        favouredBy,
        rating,
        hasSuggestion,
        CookbooksOf(recipe, cookbookNames));

    /// <summary>The cookbooks a recipe is in, by name, leaving out any that have gone.</summary>
    public static IReadOnlyList<RecipeCookbookResponse> CookbooksOf(Recipe recipe, IReadOnlyDictionary<Guid, string>? names)
    {
        if (names is null)
        {
            return [];
        }

        return recipe.CookbookIds
            .Where(names.ContainsKey)
            .Distinct()
            .Select(id => new RecipeCookbookResponse(id, names[id]))
            .OrderBy(cookbook => cookbook.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static CookbookResponse ToResponse(this Cookbook cookbook, int recipes) =>
        new(cookbook.Id, cookbook.Name, cookbook.Description, recipes);

    public static RecipeSuggestionResponse ToResponse(this RecipeSuggestion suggestion, bool stale) =>
        new(suggestion.RecipeId, suggestion.ModelName, suggestion.CreatedAt, suggestion.Status, stale, suggestion.Changes);

    public static RecipeText ToText(this RecipeDraft draft) => new(
        draft.Name,
        draft.Course,
        draft.Ingredients ?? [],
        draft.IsSlowCooker,
        draft.Servings,
        draft.Description,
        draft.Instructions,
        draft.PrepMinutes,
        draft.CookMinutes,
        draft.TotalMinutes,
        draft.SourceUrl,
        draft.Author,
        draft.YieldText,
        draft.Notes,
        draft.Tags);

    public static RecipeDraft ToDraft(this RecipeText text) => new(
        text.Name,
        text.Course,
        text.Ingredients,
        text.IsSlowCooker,
        text.Servings,
        text.Description,
        text.Instructions,
        text.PrepMinutes,
        text.CookMinutes,
        text.TotalMinutes,
        text.SourceUrl,
        text.Author,
        text.YieldText,
        text.Notes,
        text.Tags);

    /// <summary>Where the page fetches one of a recipe's stored photos.</summary>
    private static string ImageUrl(Recipe recipe, RecipeImage image) => $"/api/recipes/{recipe.Id}/images/{image.Id}";

    /// <summary>The ingredient line as written, or rebuilt from its parts for rows saved before lines were kept.</summary>
    private static string Written(RecipeIngredient ingredient) =>
        ingredient.Text.Length > 0 ? ingredient.Text : Describe(ingredient);

    /// <summary>Writes an ingredient the way it would be typed: "1.5 lb chicken thigh".</summary>
    private static string Describe(RecipeIngredient ingredient)
    {
        var amount = ingredient.Quantity is decimal quantity ? quantity.ToString("0.###", CultureInfo.InvariantCulture) : string.Empty;
        return string.Join(' ', new[] { amount, ingredient.Unit, ingredient.DisplayName }.Where(part => part.Length > 0));
    }
}
