using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Engines;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.Recipes.Extensions;
using ChefBot.Recipes.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Recipes.Managers;

/// <inheritdoc cref="IRecipeImportManager"/>
internal sealed class RecipeImportManager(
    IRecipeAccess recipes,
    IImageSourceAccess images,
    IWebPageAccess web,
    IAiAccess ai,
    ISampleRecipeAccess samples,
    IFavouriteAccess favourites,
    IReviewAccess reviews,
    IRecipeSuggestionAccess suggestions,
    ICookbookAccess cookbooks,
    IAiSettingsAccess aiSettings,
    IAdvancedSettingsAccess advancedSettings,
    IMessageAccess messages,
    TransformationEngine transformation,
    ValidationEngine validation,
    RecipeValidationEngine recipeValidation,
    RecipeHealthEngine recipeHealth,
    RecipePhotoEngine recipePhotos,
    AiModelEngine aiModels,
    TimeProvider clock) : IRecipeImportManager
{
    public async Task<IReadOnlyList<string>> FetchImagesAsync(FetchRecipeImages command, CancellationToken cancellationToken)
    {
        var recipe = await recipes.FindAsync(command.RecipeId, cancellationToken);
        if (recipe is null)
        {
            return [];
        }

        var problems = new List<string>();
        foreach (var image in TransformationEngine.PendingImages(recipe))
        {
            var alternates = command.Alternates?.GetValueOrDefault(image.SourceUrl!) ?? [];
            if (await DownloadImageAsync(image, alternates, cancellationToken) is { } reasons)
            {
                problems.Add($"A photo of {recipe.Name} wasn't kept: {string.Join(" ", reasons)}");
            }
        }

        await recipes.SaveAsync(recipe, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeChanged(recipe.Id));
        return problems;
    }

    public IReadOnlyList<RecipeFileFormatResponse> GetFileFormats() =>
        transformation.Formats.Select(format => new RecipeFileFormatResponse(format.Name, format.Extensions)).ToList();

    public async Task<FileImportResult> ImportFileAsync(ImportFileRequest request, CancellationToken cancellationToken)
    {
        var cookbookIds = await ImportCookbookAsync(request.CookbookId, cancellationToken);
        var file = transformation.ReadFile(request.FileName ?? string.Empty, request.Content ?? string.Empty, await WordsAsync(cancellationToken));
        var added = (await AddNewAsync(file.Recipes, new Dictionary<string, byte[]>(), cookbookIds, cancellationToken)).Added;
        return new FileImportResult(added, file.Recipes.Count - added, file.Skipped);
    }

    public async Task<FileImportResult> ImportArchiveAsync(string fileName, Stream archive, Guid? cookbookId, CancellationToken cancellationToken)
    {
        var cookbookIds = await ImportCookbookAsync(cookbookId, cancellationToken);
        var file = transformation.ReadArchive(fileName ?? string.Empty, archive, await WordsAsync(cancellationToken));
        var photos = file.Photos ?? new Dictionary<string, byte[]>();

        // Recipes already in the library, such as ones imported before from database.json, get a photo only when
        // they have none, so photos someone added or removed stay as they are.
        var photosAdded = 0;
        foreach (var recipe in await recipes.ListActiveAsync(cancellationToken))
        {
            if (TransformationEngine.NeedsPhoto(recipe) && photos.TryGetValue(recipe.Name, out var data)
                && PhotoFile(recipe, data) is { } photo)
            {
                await recipes.SaveAsync(recipe, cancellationToken);
                await recipes.SaveImageFileAsync(photo, cancellationToken);
                photosAdded++;
            }
        }

        var (added, newPhotos) = await AddNewAsync(file.Recipes, photos, cookbookIds, cancellationToken);
        return new FileImportResult(added, file.Recipes.Count - added, file.Skipped, photosAdded + newPhotos);
    }

    public async Task<WebImportResponse> ImportFromWebAsync(WebRecipeRequest request, CancellationToken cancellationToken)
    {
        var url = RecipeValidationEngine.RecipePageAddress(request.Url);
        var cookbookIds = await ImportCookbookAsync(request.CookbookId, cancellationToken);
        var library = await recipes.ListAllPlainAsync(cancellationToken);
        RecipeValidationEngine.PageNotInLibrary(TransformationEngine.SourceAddress(url), library);

        var reader = transformation.PageReader(url);
        var page = await web.FetchAsync(reader.PageToFetch(url), cancellationToken);
        var text = transformation.ReadPage(reader, url, page, await WordsAsync(cancellationToken));
        RecipeValidationEngine.Recipe(text);
        RecipeValidationEngine.NameNotInLibrary(text, library);

        var recipe = new Recipe { CookbookIds = cookbookIds };
        transformation.ApplyText(text, recipe, clock.GetUtcNow());
        await recipes.SaveAsync(recipe, cancellationToken);
        await RequestImagesAsync(recipe, TransformationEngine.PhotoAlternates(text, recipe));
        await messages.CommitAsync(cancellationToken, Added([recipe.Id]));
        return new WebImportResponse(recipe.ToResponse([], null, recipeHealth.Issues(recipe), cookbookNames: await cookbooks.CookbookNamesAsync(cancellationToken)), reader.Name);
    }

    public async Task<WebImportResponse> ImportFromWebAsync(string url, string? cookbookName, CancellationToken cancellationToken) =>
        await ImportFromWebAsync(new WebRecipeRequest(url, await recipeValidation.CookbookNamedAsync(cookbookName, cancellationToken)), cancellationToken);

    public async Task<RecipePhotoResponse> ReadRecipePhotoAsync(RecipePhotoRequest request, CancellationToken cancellationToken)
    {
        var photos = RecipeValidationEngine.RecipePhotos(request.Photos);
        var model = aiModels.ModelFor(AiTask.RecipeFromPhoto, await aiSettings.GetAiAsync(cancellationToken));

        var answer = await ai.AskAsync(model, recipePhotos.QuestionFor(photos), cancellationToken);
        var text = recipePhotos.ReadAnswer(answer, await WordsAsync(cancellationToken))
            .OrRuleViolation(
                "ChefBot couldn't find a recipe in that photo. Try a sharper photo with the whole recipe in view, or type it in.");
        return new RecipePhotoResponse(text.ToDraft(), model.Name);
    }

    public async Task<IReadOnlyList<SampleRecipeResponse>> GetSamplesAsync(CancellationToken cancellationToken)
    {
        var library = await recipes.ListActiveAsync(cancellationToken);
        var existing = library.Select(recipe => recipe.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return samples.All()
            .Select(sample => new SampleRecipeResponse(
                sample.Name, sample.Course, sample.IsSlowCooker, sample.Servings, sample.Ingredients, existing.Contains(sample.Name),
                sample.Description, sample.TotalMinutes))
            .ToList();
    }

    public async Task<AddSamplesResponse> AddSamplesAsync(AddSamplesRequest request, CancellationToken cancellationToken)
    {
        var wanted = (request.Names ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var chosen = samples.All().Where(sample => wanted.Contains(sample.Name)).ToList();
        return new AddSamplesResponse(await AddNewAsync(chosen, cancellationToken));
    }

    public async Task<RecipeSuggestionResponse> SuggestDetailsAsync(Guid id, CancellationToken cancellationToken)
    {
        var recipe = await ActiveAsync(id, cancellationToken);
        var model = aiModels.ModelFor(AiTask.RecipeDetails, await aiSettings.GetAiAsync(cancellationToken));

        var suggestion = await SuggestAsync(recipe, model, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return suggestion.ToResponse(stale: false);
    }

    public async Task<RecipeSuggestionResponse> GetSuggestionAsync(Guid id, CancellationToken cancellationToken)
    {
        var recipe = await ActiveAsync(id, cancellationToken);
        var suggestion = RecipeValidationEngine.Suggestion(await suggestions.FindAsync(recipe.Id, cancellationToken));
        return suggestion.ToResponse(stale: suggestion.BasedOn != recipe.SuggestionFingerprint());
    }

    public async Task<RecipeResponse> ApplySuggestionAsync(Guid id, ApplySuggestionRequest request, CancellationToken cancellationToken)
    {
        var recipe = await ActiveAsync(id, cancellationToken);
        var suggestion = RecipeValidationEngine.Suggestion(await suggestions.FindAsync(recipe.Id, cancellationToken));
        var chosen = RecipeValidationEngine.ChangesToApply(suggestion, recipe.SuggestionFingerprint(), request.ChangeIds);

        var text = recipeHealth.Apply(recipe.ToRecipeText(), chosen);
        RecipeValidationEngine.Recipe(text);
        transformation.ApplyText(text, recipe, clock.GetUtcNow());
        suggestion.Status = RecipeSuggestionStatus.Applied;
        suggestion.BasedOn = recipe.SuggestionFingerprint();
        await recipes.SaveAsync(recipe, cancellationToken);
        await suggestions.SaveAsync(suggestion, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeChanged(recipe.Id), new RecipeSuggestionsChanged(recipe.Id));
        return await ResponseAsync(recipe, cancellationToken);
    }

    public async Task DismissSuggestionAsync(Guid id, CancellationToken cancellationToken)
    {
        var recipe = await ActiveAsync(id, cancellationToken);
        if (await suggestions.FindAsync(recipe.Id, cancellationToken) is not { Status: RecipeSuggestionStatus.Waiting } suggestion)
        {
            return;
        }

        suggestion.Status = RecipeSuggestionStatus.Dismissed;
        await suggestions.SaveAsync(suggestion, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeSuggestionsChanged(recipe.Id));
    }

    public async Task<DetailsSweepStatusResponse> GetDetailsSweepAsync(CancellationToken cancellationToken)
    {
        var model = aiModels.ModelOrNull(AiTask.RecipeDetails, await aiSettings.GetAiAsync(cancellationToken));
        var library = await recipes.ListActiveAsync(cancellationToken);
        var saved = (await suggestions.ListAllAsync(cancellationToken)).ToDictionary(suggestion => suggestion.RecipeId);
        var waiting = library.Count(recipe => saved.TryGetValue(recipe.Id, out var suggestion)
            && suggestion.Status == RecipeSuggestionStatus.Waiting && suggestion.BasedOn == recipe.SuggestionFingerprint());
        return new DetailsSweepStatusResponse(SweepCandidates(library, saved).Count, waiting, model?.Name);
    }

    public async Task<DetailsSweepResponse> StartDetailsSweepAsync(CancellationToken cancellationToken)
    {
        var model = aiModels.ModelFor(AiTask.RecipeDetails, await aiSettings.GetAiAsync(cancellationToken));
        var library = await recipes.ListActiveAsync(cancellationToken);
        var saved = (await suggestions.ListAllAsync(cancellationToken)).ToDictionary(suggestion => suggestion.RecipeId);

        var queued = SweepCandidates(library, saved);
        foreach (var recipe in queued)
        {
            await messages.PublishAsync(new SuggestRecipeDetails(recipe.Id));
        }

        await messages.CommitAsync(cancellationToken);
        return new DetailsSweepResponse(queued.Count, model.Name);
    }

    public async Task<bool> SuggestDetailsForSweepAsync(SuggestRecipeDetails command, CancellationToken cancellationToken)
    {
        if (await recipes.FindAsync(command.RecipeId, cancellationToken) is not { IsArchived: false } recipe
            || recipeHealth.Gaps(recipe).Count == 0
            || (await suggestions.FindAsync(recipe.Id, cancellationToken))?.BasedOn == recipe.SuggestionFingerprint())
        {
            return false;
        }

        var model = aiModels.ModelFor(AiTask.RecipeDetails, await aiSettings.GetAiAsync(cancellationToken));
        await SuggestAsync(recipe, model, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>The household's words for sorting imported recipes into courses.</summary>
    private async Task<ClassifierWords> WordsAsync(CancellationToken cancellationToken) =>
        (await advancedSettings.GetAdvancedAsync(cancellationToken)).Words;

    /// <summary>Adds the recipes whose names aren't in the library yet.</summary>
    /// <returns>How many were added.</returns>
    private async Task<int> AddNewAsync(IReadOnlyList<RecipeText> candidates, CancellationToken cancellationToken) =>
        (await AddNewAsync(candidates, new Dictionary<string, byte[]>(), [], cancellationToken)).Added;

    /// <summary>
    /// Adds the recipes not in the library yet, with their photo from <paramref name="photos"/> (by recipe name) when
    /// it is one ChefBot can show, in the cookbooks given, and commits. Returns how many recipes and photos were added.
    /// </summary>
    private async Task<(int Added, int Photos)> AddNewAsync(
        IReadOnlyList<RecipeText> candidates,
        IReadOnlyDictionary<string, byte[]> photos,
        IReadOnlyList<Guid> cookbookIds,
        CancellationToken cancellationToken)
    {
        var fresh = transformation.NotYetInLibrary(candidates, await recipes.ListAllPlainAsync(cancellationToken));
        var photosAdded = 0;
        var added = new List<Guid>();
        foreach (var text in fresh)
        {
            RecipeValidationEngine.Recipe(text);
            var recipe = new Recipe { CookbookIds = [.. cookbookIds] };
            transformation.ApplyText(text, recipe, clock.GetUtcNow());
            var photo = photos.TryGetValue(recipe.Name, out var data) ? PhotoFile(recipe, data) : null;
            await recipes.SaveAsync(recipe, cancellationToken);
            added.Add(recipe.Id);
            if (photo is not null)
            {
                await recipes.SaveImageFileAsync(photo, cancellationToken);
                photosAdded++;
            }

            await RequestImagesAsync(recipe);
        }

        if (added.Count > 0)
        {
            await messages.PublishAsync(Added(added));
        }

        await messages.CommitAsync(cancellationToken);
        return (fresh.Count, photosAdded);
    }

    /// <summary>
    /// Puts an imported photo on the recipe, after its others, and returns its bytes to store once the recipe is
    /// saved. Null, leaving the recipe alone, when the file isn't an image ChefBot can show or the recipe is full.
    /// </summary>
    private RecipeImageFile? PhotoFile(Recipe recipe, byte[] data)
    {
        string contentType;
        try
        {
            RecipeValidationEngine.RoomForImage(recipe);
            contentType = RecipeValidationEngine.Image(data);
        }
        catch (RuleViolationException)
        {
            return null;
        }

        var image = TransformationEngine.AddUploadedImage(recipe, contentType, clock.GetUtcNow());
        return new RecipeImageFile(image.Id, contentType, data);
    }

    /// <summary>
    /// Downloads a waiting photo and stores it. Only a file too large to keep moves on to the next of
    /// <paramref name="alternates"/>: other failures stop, so the cover isn't swapped for a passing fault.
    /// </summary>
    /// <returns>Null when the photo was kept, otherwise what went wrong with each address tried.</returns>
    private async Task<IReadOnlyList<string>?> DownloadImageAsync(RecipeImage image, IReadOnlyList<string> alternates, CancellationToken cancellationToken)
    {
        var reasons = new List<string>();
        foreach (var url in (string[])[image.SourceUrl!, .. alternates])
        {
            try
            {
                var data = await images.DownloadAsync(url, RecipeValidationEngine.MaxImageBytes, cancellationToken);
                if (RecipeValidationEngine.ImageTooLarge(data))
                {
                    reasons.Add($"{url} is larger than {RecipeValidationEngine.MaxImageBytes / 1024 / 1024} MB.");
                    continue;
                }

                var contentType = RecipeValidationEngine.Image(data);
                await recipes.SaveImageFileAsync(new RecipeImageFile(image.Id, contentType, data), cancellationToken);
                image.ContentType = contentType;
                image.SourceUrl = url;
                return null;
            }
            catch (Exception exception) when (exception is RecipeSourceException or RuleViolationException)
            {
                reasons.Add($"{url}: {exception.Message}");
                break;
            }
        }

        return reasons;
    }

    /// <summary>Asks for the recipe's photos, with any alternates by address, to be downloaded once this change is saved.</summary>
    private async Task RequestImagesAsync(Recipe recipe, IReadOnlyDictionary<string, IReadOnlyList<string>>? alternates = null)
    {
        if (TransformationEngine.PendingImages(recipe).Count > 0)
        {
            await messages.PublishAsync(new FetchRecipeImages(recipe.Id, alternates is { Count: > 0 } ? alternates : null));
        }
    }

    /// <summary>Recipes were added today; the library, the food history and the achievements follow.</summary>
    private RecipesAdded Added(IReadOnlyList<Guid> recipeIds) => new(recipeIds, clock.Today(), clock.GetUtcNow());

    /// <summary>The cookbook imported recipes go in, as a list for <see cref="Recipe.CookbookIds"/>: empty for none.</summary>
    /// <exception cref="Contracts.NotFoundException">The cookbook doesn't exist.</exception>
    private async Task<List<Guid>> ImportCookbookAsync(Guid? cookbookId, CancellationToken cancellationToken)
    {
        if (cookbookId is not Guid id)
        {
            return [];
        }

        var cookbook = await recipeValidation.CookbookAsync(id, cancellationToken);
        return [cookbook.Id];
    }

    /// <summary>Recipes missing details that have no suggestion for how they are now, whatever became of it.</summary>
    private List<Recipe> SweepCandidates(IReadOnlyList<Recipe> library, IReadOnlyDictionary<Guid, RecipeSuggestion> saved) =>
        library
            .Where(recipe => recipeHealth.Gaps(recipe).Count > 0)
            .Where(recipe => !saved.TryGetValue(recipe.Id, out var suggestion) || suggestion.BasedOn != recipe.SuggestionFingerprint())
            .ToList();

    /// <summary>Asks the model what the recipe is missing and keeps what it suggests, replacing any earlier suggestion.</summary>
    private async Task<RecipeSuggestion> SuggestAsync(Recipe recipe, AiModel model, CancellationToken cancellationToken)
    {
        var answer = await ai.AskAsync(model, recipeHealth.Question(recipe), cancellationToken);
        var changes = recipeHealth.Changes(recipe, answer);
        var suggestion = new RecipeSuggestion
        {
            RecipeId = recipe.Id,
            BasedOn = recipe.SuggestionFingerprint(),
            ModelName = model.Name,
            CreatedAt = clock.GetUtcNow(),
            Status = changes.Count > 0 ? RecipeSuggestionStatus.Waiting : RecipeSuggestionStatus.NothingToAdd,
            Changes = changes,
        };
        await suggestions.SaveAsync(suggestion, cancellationToken);
        await messages.PublishAsync(new RecipeSuggestionsChanged(recipe.Id));
        return suggestion;
    }

    /// <summary>A recipe in full, with who has it as a favourite and how it is rated.</summary>
    private Task<RecipeResponse> ResponseAsync(Recipe recipe, CancellationToken cancellationToken) =>
        recipe.ResponseAsync(recipeHealth.Issues(recipe), favourites, reviews, suggestions, cookbooks, cancellationToken);

    /// <summary>A recipe that can be planned.</summary>
    /// <exception cref="NotFoundException">There is no such recipe, or it has been archived.</exception>
    private async Task<Recipe> ActiveAsync(Guid id, CancellationToken cancellationToken) =>
        RecipeValidationEngine.Active(await validation.RecipeAsync(id, cancellationToken));
}
