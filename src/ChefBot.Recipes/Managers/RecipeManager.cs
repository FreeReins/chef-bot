using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Engines;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.Recipes.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Recipes.Managers;

/// <inheritdoc cref="IRecipeManager"/>
/// <remarks>
/// Cookbooks are named groups of recipes. A recipe can be in any number of them, or none, and which ones is kept on
/// the recipe. Removing a cookbook leaves its recipes in the library.
/// </remarks>
internal sealed class RecipeManager(
    IRecipeAccess recipes,
    IFavouriteAccess favourites,
    IReviewAccess reviews,
    IRecipeSuggestionAccess suggestions,
    ICookbookAccess cookbooks,
    IMessageAccess messages,
    TransformationEngine transformation,
    ValidationEngine validation,
    RecipeValidationEngine recipeValidation,
    RecipeHealthEngine recipeHealth,
    TimeProvider clock) : IRecipeManager
{
    /// <summary>The page size used when a search asks for none.</summary>
    private const int DefaultPageSize = 25;

    private const int MaxPageSize = 100;

    public async Task<IReadOnlyList<RecipeResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var library = await recipes.ListActiveAsync(cancellationToken);
        var favoured = await favourites.FavouredByAsync(library, cancellationToken);
        var rated = await reviews.RatedAsync(library, cancellationToken);
        var suggested = await suggestions.SuggestedAsync(library, cancellationToken);
        var names = await cookbooks.CookbookNamesAsync(cancellationToken);
        return library.Select(recipe => recipe.ToResponse(favoured(recipe), rated(recipe), recipeHealth.Issues(recipe), suggested(recipe), names)).ToList();
    }

    public async Task<RecipePageResponse> SearchAsync(RecipeSearchRequest request, CancellationToken cancellationToken)
    {
        var page = Math.Max(request.Page, 1);
        var pageSize = request.PageSize < 1 ? DefaultPageSize : Math.Min(request.PageSize, MaxPageSize);
        var words = (request.Query ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var cookbook = request.Cookbook;
        if (!string.IsNullOrWhiteSpace(request.CookbookName))
        {
            cookbook = await recipeValidation.CookbookNamedAsync(request.CookbookName, cancellationToken);
        }

        var query = new RecipeQuery(
            words,
            request.Course,
            (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue),
            pageSize,
            (request.Tags ?? []).Where(tag => !string.IsNullOrWhiteSpace(tag)).Select(tag => tag.Trim()).ToList(),
            request.Favourites,
            request.FavouredBy,
            request.SlowCooker,
            request.ReadyWithin is > 0 ? request.ReadyWithin : null,
            request.WithSuggestions,
            cookbook);

        var found = await recipes.SearchActiveAsync(query, cancellationToken);
        var librarySize = await recipes.CountActiveAsync(cancellationToken);
        var favoured = await favourites.FavouredByAsync(found.Recipes, cancellationToken);
        var rated = await reviews.RatedAsync(found.Recipes, cancellationToken);
        var suggested = await suggestions.SuggestedAsync(found.Recipes, cancellationToken);
        var names = await cookbooks.CookbookNamesAsync(cancellationToken);
        return new RecipePageResponse(
            found.Recipes.Select(recipe => recipe.ToSummary(favoured(recipe), rated(recipe), suggested(recipe), names)).ToList(),
            found.Total,
            page,
            pageSize,
            librarySize);
    }

    public async Task<RecipeFiltersResponse> GetFiltersAsync(CancellationToken cancellationToken)
    {
        var tags = (await recipes.ListActiveTagsAsync(cancellationToken))
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Select(tag => tag.Trim())
            .GroupBy(tag => tag, StringComparer.OrdinalIgnoreCase)
            .Select(tag => new RecipeTagResponse(
                tag.GroupBy(spelling => spelling, StringComparer.Ordinal).OrderByDescending(spelling => spelling.Count()).First().Key,
                tag.Count()))
            .OrderByDescending(tag => tag.Recipes)
            .ThenBy(tag => tag.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var people = (await favourites.ListPeopleAsync(cancellationToken))
            .Select(person => new FavouriteResponse(person.UserId, person.Name))
            .ToList();
        return new RecipeFiltersResponse(tags, people, await ListCookbooksAsync(cancellationToken));
    }

    public async Task<RecipeHealthResponse> GetHealthAsync(Guid? cookbookId, CancellationToken cancellationToken)
    {
        // A cookbook's report looks only at its recipes: their checks, and names and tags shared among them.
        Cookbook? cookbook = null;
        if (cookbookId is Guid id)
        {
            cookbook = await recipeValidation.CookbookAsync(id, cancellationToken);
        }

        var library = (await recipes.ListActiveAsync(cancellationToken))
            .Where(recipe => cookbook is null || recipe.CookbookIds.Contains(cookbook.Id))
            .ToList();
        var issues = library.ToDictionary(recipe => recipe.Id, recipeHealth.Issues);
        var checks = RecipeHealthEngine.All
            .Select(issue => new RecipeHealthCheck(issue, library.Where(recipe => issues[recipe.Id].Contains(issue)).Select(Ref).ToList()))
            .ToList();
        var duplicates = recipeHealth.Duplicates(library).Select(group => new RecipeDuplicateGroup(group.Select(Ref).ToList())).ToList();
        var rareTags = recipeHealth.RareTags(library).Select(used => new RecipeRareTag(used.Tag, Ref(used.Recipe))).ToList();
        return new RecipeHealthResponse(
            library.Count,
            issues.Values.Count(found => found.Count == 0),
            checks,
            duplicates,
            rareTags,
            cookbook is null ? null : new RecipeCookbookResponse(cookbook.Id, cookbook.Name));
    }

    public async Task<RecipeResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await ResponseAsync(await ActiveAsync(id, cancellationToken), cancellationToken);

    public async Task<RecipeExportFile> ExportAsync(Guid id, RecipeExportFormat format, CancellationToken cancellationToken) =>
        TransformationEngine.ExportFile(await ActiveAsync(id, cancellationToken), format);

    public async Task<RecipeExportFile> ExportAllAsync(RecipeExportFormat format, CancellationToken cancellationToken) =>
        TransformationEngine.ExportFile(
            await recipes.ListActiveAsync(cancellationToken), DateOnly.FromDateTime(clock.GetLocalNow().DateTime), format);

    public async Task<RecipeResponse> CreateAsync(RecipeDraft draft, CancellationToken cancellationToken)
    {
        var text = draft.ToText();
        RecipeValidationEngine.Recipe(text);

        var recipe = new Recipe();
        transformation.ApplyText(text, recipe, clock.GetUtcNow());
        if (draft.CookbookIds is not null)
        {
            recipe.CookbookIds = await recipeValidation.CookbookIdsAsync(draft.CookbookIds, cancellationToken);
        }

        await recipes.SaveAsync(recipe, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipesAdded([recipe.Id], clock.Today(), clock.GetUtcNow()));
        return recipe.ToResponse([], null, recipeHealth.Issues(recipe), cookbookNames: await cookbooks.CookbookNamesAsync(cancellationToken));
    }

    public async Task<RecipeResponse> UpdateAsync(Guid id, RecipeDraft draft, CancellationToken cancellationToken)
    {
        var recipe = await validation.RecipeAsync(id, cancellationToken);
        var text = draft.ToText();
        RecipeValidationEngine.Recipe(text);

        transformation.ApplyText(text, recipe, clock.GetUtcNow());
        if (draft.CookbookIds is not null)
        {
            recipe.CookbookIds = await recipeValidation.CookbookIdsAsync(draft.CookbookIds, cancellationToken);
        }

        await recipes.SaveAsync(recipe, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeChanged(recipe.Id));
        return await ResponseAsync(recipe, cancellationToken);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        var recipe = await validation.RecipeAsync(id, cancellationToken);
        if (!recipe.IsArchived)
        {
            await messages.PublishAsync(new RecipeArchived(recipe.Id, clock.Today(), clock.GetUtcNow()));
        }

        recipe.IsArchived = true;
        await recipes.SaveAsync(recipe, cancellationToken);
        await suggestions.RemoveAsync(recipe.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken);
    }

    public async Task<RecipeImageContent> GetImageAsync(Guid id, Guid imageId, CancellationToken cancellationToken)
    {
        var file = (await recipes.GetImageFileAsync(id, imageId, cancellationToken))
            .OrNotFound($"There is no stored photo with id {imageId} on that recipe.");
        return new RecipeImageContent(file.ContentType, file.Data);
    }

    public async Task<RecipeResponse> AddImageAsync(Guid id, AddRecipeImageRequest request, CancellationToken cancellationToken)
    {
        var recipe = await validation.RecipeAsync(id, cancellationToken);
        RecipeValidationEngine.RoomForImage(recipe);
        var contentType = RecipeValidationEngine.Image(request.Data);

        var image = TransformationEngine.AddUploadedImage(recipe, contentType, clock.GetUtcNow());
        await recipes.SaveAsync(recipe, cancellationToken);
        await recipes.SaveImageFileAsync(new RecipeImageFile(image.Id, contentType, request.Data!), cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeChanged(recipe.Id));
        return await ResponseAsync(recipe, cancellationToken);
    }

    public async Task<RecipeResponse> RemoveImageAsync(Guid id, Guid imageId, CancellationToken cancellationToken)
    {
        var recipe = await validation.RecipeAsync(id, cancellationToken);
        RecipeValidationEngine.ImageOn(recipe, imageId);

        TransformationEngine.RemoveImage(recipe, imageId, clock.GetUtcNow());
        await recipes.SaveAsync(recipe, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeChanged(recipe.Id));
        return await ResponseAsync(recipe, cancellationToken);
    }

    public async Task<RecipeResponse> RemoveTagAsync(Guid id, string? tag, CancellationToken cancellationToken)
    {
        var unwanted = RecipeValidationEngine.Tag(tag);
        var recipe = await validation.RecipeAsync(id, cancellationToken);
        if (TransformationEngine.RemoveTag(recipe, unwanted, clock.GetUtcNow()))
        {
            await recipes.SaveAsync(recipe, cancellationToken);
            await messages.CommitAsync(cancellationToken, new RecipeChanged(recipe.Id));
        }

        return await ResponseAsync(recipe, cancellationToken);
    }

    public async Task<IReadOnlyList<CookbookResponse>> ListCookbooksAsync(CancellationToken cancellationToken)
    {
        var counts = await recipes.CountActiveByCookbookAsync(cancellationToken);
        return (await cookbooks.ListAsync(cancellationToken))
            .Select(cookbook => cookbook.ToResponse(counts.GetValueOrDefault(cookbook.Id)))
            .ToList();
    }

    public async Task<CookbookResponse> CreateCookbookAsync(CookbookDraft draft, CancellationToken cancellationToken)
    {
        var (name, description) = await recipeValidation.CookbookDraftAsync(draft, renaming: null, cancellationToken);
        var cookbook = new Cookbook { Name = name, Description = description, UpdatedAt = clock.GetUtcNow() };
        await cookbooks.SaveAsync(cookbook, cancellationToken);
        await messages.CommitAsync(cancellationToken, new CookbooksChanged());
        return cookbook.ToResponse(0);
    }

    public async Task<CookbookResponse> UpdateCookbookAsync(Guid id, CookbookDraft draft, CancellationToken cancellationToken)
    {
        var cookbook = await recipeValidation.CookbookAsync(id, cancellationToken);
        (cookbook.Name, cookbook.Description) = await recipeValidation.CookbookDraftAsync(draft, renaming: id, cancellationToken);
        cookbook.UpdatedAt = clock.GetUtcNow();
        await cookbooks.SaveAsync(cookbook, cancellationToken);
        await messages.CommitAsync(cancellationToken, new CookbooksChanged());
        return await CookbookResponseAsync(cookbook, cancellationToken);
    }

    public async Task RemoveCookbookAsync(Guid id, CancellationToken cancellationToken)
    {
        var cookbook = await cookbooks.FindAsync(id, cancellationToken);
        var members = await recipes.ListInCookbookAsync(id, cancellationToken);
        if (cookbook is null && members.Count == 0)
        {
            return;
        }

        foreach (var recipe in members)
        {
            recipe.CookbookIds.RemoveAll(cookbookId => cookbookId == id);
            await recipes.SaveAsync(recipe, cancellationToken);
        }

        await cookbooks.RemoveAsync(id, cancellationToken);
        await messages.CommitAsync(
            cancellationToken,
            new CookbookRemoved(id), // plan style rules stop naming it, in the background
            new CookbooksChanged());
    }

    public async Task<CookbookResponse> AddToCookbookAsync(Guid id, CookbookRecipesRequest request, CancellationToken cancellationToken)
    {
        var cookbook = await recipeValidation.CookbookAsync(id, cancellationToken);
        var chosen = await recipeValidation.RecipesForCookbookAsync(request?.RecipeIds, cancellationToken);
        var added = 0;
        foreach (var recipe in chosen.Where(recipe => !recipe.CookbookIds.Contains(id)))
        {
            recipe.CookbookIds.Add(id);
            await recipes.SaveAsync(recipe, cancellationToken);
            added++;
        }

        if (added > 0)
        {
            await messages.CommitAsync(cancellationToken, new CookbooksChanged());
        }

        return await CookbookResponseAsync(cookbook, cancellationToken);
    }

    public async Task<CookbookResponse> RemoveFromCookbookAsync(Guid id, Guid recipeId, CancellationToken cancellationToken)
    {
        var cookbook = await recipeValidation.CookbookAsync(id, cancellationToken);
        var recipe = await validation.RecipeAsync(recipeId, cancellationToken);
        if (recipe.CookbookIds.RemoveAll(cookbookId => cookbookId == id) > 0)
        {
            await recipes.SaveAsync(recipe, cancellationToken);
            await messages.CommitAsync(cancellationToken, new CookbooksChanged());
        }

        return await CookbookResponseAsync(cookbook, cancellationToken);
    }

    public async Task<RecipeExportFile> ExportCookbookAsync(Guid id, RecipeExportFormat format, CancellationToken cancellationToken)
    {
        var cookbook = await recipeValidation.CookbookAsync(id, cancellationToken);
        var members = (await recipes.ListInCookbookAsync(id, cancellationToken)).Where(recipe => !recipe.IsArchived);
        return TransformationEngine.ExportFile(members, cookbook, format);
    }

    public async Task<int> RefreshIngredientNamesAsync(RefreshIngredientNames command, CancellationToken cancellationToken)
    {
        var changed = 0;
        foreach (var recipe in await recipes.ListAllAsync(cancellationToken))
        {
            if (transformation.RefreshIngredientNames(recipe))
            {
                await recipes.SaveAsync(recipe, cancellationToken);
                changed++;
            }
        }

        if (changed > 0)
        {
            await messages.CommitAsync(cancellationToken, new IngredientNamesChanged(changed));
        }

        return changed;
    }

    private async Task<CookbookResponse> CookbookResponseAsync(Cookbook cookbook, CancellationToken cancellationToken) =>
        cookbook.ToResponse((await recipes.CountActiveByCookbookAsync(cancellationToken)).GetValueOrDefault(cookbook.Id));

    private static RecipeRef Ref(Recipe recipe) => new(recipe.Id, recipe.Name);

    /// <summary>A recipe in full, with who has it as a favourite and how it is rated.</summary>
    private Task<RecipeResponse> ResponseAsync(Recipe recipe, CancellationToken cancellationToken) =>
        recipe.ResponseAsync(recipeHealth.Issues(recipe), favourites, reviews, suggestions, cookbooks, cancellationToken);

    /// <summary>A recipe that can be planned.</summary>
    /// <exception cref="NotFoundException">There is no such recipe, or it has been archived.</exception>
    private async Task<Recipe> ActiveAsync(Guid id, CancellationToken cancellationToken) =>
        RecipeValidationEngine.Active(await validation.RecipeAsync(id, cancellationToken));
}
