using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// The recipe library in ChefBot's own database: recipes, their photos, cookbooks, exports and how complete they are.
/// </summary>
public interface IRecipeManager
{
    /// <summary>Recipes that can be planned, by name.</summary>
    Task<IReadOnlyList<RecipeResponse>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// One page of the recipes that can be planned, in course order and then by name, keeping those whose name,
    /// ingredients or tags contain every word of the query and that pass every filter asked for. A page past the last
    /// comes back empty.
    /// </summary>
    Task<RecipePageResponse> SearchAsync(RecipeSearchRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// <see cref="SearchAsync(RecipeSearchRequest, CancellationToken)"/>, with the cookbook named rather than chosen by
    /// id, as an AI assistant gives it. The name replaces the request's <see cref="RecipeSearchRequest.Cookbook"/>.
    /// </summary>
    /// <param name="request">The search.</param>
    /// <param name="cookbookName">Only recipes in the cookbook with this name, in any case; null or empty for any.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <exception cref="NotFoundException">There is no cookbook with that name.</exception>
    Task<RecipePageResponse> SearchAsync(RecipeSearchRequest request, string? cookbookName, CancellationToken cancellationToken);

    /// <summary>What the library can be filtered by: its tags, the people who have favourites, and the cookbooks.</summary>
    Task<RecipeFiltersResponse> GetFiltersAsync(CancellationToken cancellationToken);

    /// <summary>
    /// How complete the recipes that can be planned are: each check with the recipes that fail it, recipes that share
    /// a name, and tags only one recipe uses. With a cookbook, only the recipes in it are looked at.
    /// </summary>
    /// <exception cref="NotFoundException">The cookbook doesn't exist.</exception>
    Task<RecipeHealthResponse> GetHealthAsync(Guid? cookbookId, CancellationToken cancellationToken);

    /// <summary>One recipe that can be planned, in full.</summary>
    /// <exception cref="NotFoundException">There is no such recipe, or it has been archived.</exception>
    Task<RecipeResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// One recipe as a file: schema.org JSON-LD for other recipe apps or another ChefBot, or a PDF, Markdown or text
    /// file to read and keep.
    /// </summary>
    /// <exception cref="NotFoundException">There is no such recipe, or it has been archived.</exception>
    Task<RecipeExportFile> ExportAsync(Guid id, RecipeExportFormat format, CancellationToken cancellationToken);

    /// <summary>Every recipe that can be planned, in name order, in one file of the given format.</summary>
    Task<RecipeExportFile> ExportAllAsync(RecipeExportFormat format, CancellationToken cancellationToken);

    /// <summary>Every cookbook, by name, with how many recipes that can be planned are in each.</summary>
    Task<IReadOnlyList<CookbookResponse>> ListCookbooksAsync(CancellationToken cancellationToken);

    /// <summary>Makes a new, empty cookbook.</summary>
    /// <exception cref="RuleViolationException">The name is missing, too long, or another cookbook has it.</exception>
    Task<CookbookResponse> CreateCookbookAsync(CookbookDraft draft, CancellationToken cancellationToken);

    /// <summary>Renames a cookbook, or changes its description. Its recipes stay in it.</summary>
    /// <exception cref="NotFoundException">There is no such cookbook.</exception>
    /// <exception cref="RuleViolationException">The name is missing, too long, or another cookbook has it.</exception>
    Task<CookbookResponse> UpdateCookbookAsync(Guid id, CookbookDraft draft, CancellationToken cancellationToken);

    /// <summary>
    /// Removes a cookbook. Its recipes stay in the library and in any other cookbooks; plan style rules stop naming it.
    /// Removing one that has gone already changes nothing.
    /// </summary>
    Task RemoveCookbookAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Puts recipes in a cookbook. Ones already in it stay as they are.</summary>
    /// <exception cref="NotFoundException">There is no such cookbook, or a recipe isn't in the library.</exception>
    Task<CookbookResponse> AddToCookbookAsync(Guid id, CookbookRecipesRequest request, CancellationToken cancellationToken);

    /// <summary>Takes a recipe out of a cookbook; it stays in the library. Doing it twice changes nothing.</summary>
    /// <exception cref="NotFoundException">There is no such cookbook or recipe.</exception>
    Task<CookbookResponse> RemoveFromCookbookAsync(Guid id, Guid recipeId, CancellationToken cancellationToken);

    /// <summary>The recipes in a cookbook that can be planned, in name order, in one file named after the cookbook.</summary>
    /// <exception cref="NotFoundException">There is no such cookbook.</exception>
    Task<RecipeExportFile> ExportCookbookAsync(Guid id, RecipeExportFormat format, CancellationToken cancellationToken);

    Task<RecipeResponse> CreateAsync(RecipeDraft draft, CancellationToken cancellationToken);

    /// <summary>Saves an edit.</summary>
    Task<RecipeResponse> UpdateAsync(Guid id, RecipeDraft draft, CancellationToken cancellationToken);

    /// <summary>Stops a recipe from being planned. Past plans keep showing it.</summary>
    Task ArchiveAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>A stored photo of a recipe.</summary>
    /// <exception cref="NotFoundException">The recipe, or a stored photo with that id on it, doesn't exist.</exception>
    Task<RecipeImageContent> GetImageAsync(Guid id, Guid imageId, CancellationToken cancellationToken);

    /// <summary>Adds an uploaded photo after the recipe's others.</summary>
    /// <exception cref="RuleViolationException">The file isn't a JPEG, PNG, WebP or GIF image, is too large, or the recipe has too many photos.</exception>
    Task<RecipeResponse> AddImageAsync(Guid id, AddRecipeImageRequest request, CancellationToken cancellationToken);

    /// <summary>Removes a photo.</summary>
    Task<RecipeResponse> RemoveImageAsync(Guid id, Guid imageId, CancellationToken cancellationToken);

    /// <summary>
    /// Looks every saved recipe's ingredients up in the ingredient catalog again, from the lines the recipes write, so
    /// a change to the catalog reaches recipes saved before it. Announces <see cref="IngredientNamesChanged"/> when any
    /// recipe changed. Safe to run any number of times: a second run changes nothing. Returns how many recipes changed.
    /// </summary>
    Task<int> RefreshIngredientNamesAsync(RefreshIngredientNames command, CancellationToken cancellationToken);
}
