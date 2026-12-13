namespace ChefBot.Contracts.Messages;

/// <summary>How complete the recipe library is: what each recipe is missing, and names and tags to tidy up.</summary>
/// <param name="Recipes">How many recipes can be planned.</param>
/// <param name="Complete">How many of them have no issues.</param>
/// <param name="Checks">Every check, in a fixed order, each with the recipes that fail it.</param>
/// <param name="Duplicates">Groups of recipes that share a name.</param>
/// <param name="RareTags">Tags only one recipe uses, often a near copy of another tag.</param>
/// <param name="Cookbook">The cookbook the report covers, or null for the whole library.</param>
/// <param name="PhotosToFetch">
/// How many recipes with no photo came from a web page, whose photo ChefBot can look for again with
/// <see cref="Services.IRecipeImportManager.FetchMissingPhotosAsync"/>.
/// </param>
public sealed record RecipeHealthResponse(
    int Recipes,
    int Complete,
    IReadOnlyList<RecipeHealthCheck> Checks,
    IReadOnlyList<RecipeDuplicateGroup> Duplicates,
    IReadOnlyList<RecipeRareTag> RareTags,
    RecipeCookbookResponse? Cookbook = null,
    int PhotosToFetch = 0);
