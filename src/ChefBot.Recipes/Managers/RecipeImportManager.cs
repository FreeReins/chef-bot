using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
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
    IFavouriteAccess favourites,
    IReviewAccess reviews,
    IRecipeSuggestionAccess suggestions,
    IImageSourceAccess images,
    IWebPageAccess web,
    IAiAccess ai,
    ISampleRecipeAccess samples,
    ICookbookAccess cookbooks,
    IAiSettingsAccess aiSettings,
    IFeatureSettingsAccess featureSettings,
    IAdvancedSettingsAccess advancedSettings,
    IMessageAccess messages,
    TransformationEngine transformation,
    RecipeValidationEngine recipeValidation,
    RecipeHealthEngine recipeHealth,
    RecipePhotoEngine recipePhotos,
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
        foreach (var image in recipe.PendingImages())
        {
            var alternates = command.Alternates?.GetValueOrDefault(image.SourceUrl!) ?? [];
            var reasons = await DownloadImageAsync(image, alternates, cancellationToken);
            if (reasons is not null)
            {
                problems.Add($"A photo of {recipe.Name} wasn't kept: {string.Join(" ", reasons)}");
            }
        }

        await recipes.SaveAsync(recipe, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeChanged(recipe.Id));
        return problems;
    }

    public async Task<PhotoFetchResponse> FetchMissingPhotosAsync(Guid? cookbookId, CancellationToken cancellationToken)
    {
        Cookbook? cookbook = null;
        if (cookbookId is Guid id)
        {
            cookbook = await recipeValidation.CookbookAsync(id, cancellationToken);
        }

        var queued = (await recipes.ListActiveAsync(cancellationToken))
            .Where(recipe => (cookbook is null || recipe.CookbookIds.Contains(cookbook.Id)) && recipeHealth.PhotoCanBeFetched(recipe))
            .ToList();
        foreach (var recipe in queued)
        {
            await messages.PublishAsync(new FetchRecipePhoto(recipe.Id));
        }

        await messages.CommitAsync(cancellationToken);
        return new PhotoFetchResponse(queued.Count);
    }

    public async Task<string?> FetchPhotoAsync(FetchRecipePhoto command, CancellationToken cancellationToken)
    {
        var recipe = await recipes.FindAsync(command.RecipeId, cancellationToken);
        if (recipe is not { IsArchived: false } || !recipeHealth.PhotoCanBeFetched(recipe))
        {
            return null;
        }

        var url = recipeValidation.RecipePageAddress(recipe.SourceUrl);
        var reader = transformation.PageReader(url);
        var page = await web.FetchAsync(reader.PageToFetch(url), cancellationToken);
        var text = transformation.ReadPage(reader, url, page, await WordsAsync(cancellationToken));
        if (text.ImageUrls is not { Count: > 0 })
        {
            return $"{recipe.SourceUrl} has no photo of {recipe.Name}.";
        }

        transformation.ReplacePhotoSources(recipe, text, clock.GetUtcNow());
        await recipes.SaveAsync(recipe, cancellationToken);
        await RequestImagesAsync(recipe, transformation.PhotoAlternates(text, recipe));
        await messages.CommitAsync(cancellationToken);
        return null;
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
            if (recipe.NeedsPhoto() && photos.TryGetValue(recipe.Name, out var data)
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
        var url = recipeValidation.RecipePageAddress(request.Url);
        var cookbookIds = await ImportCookbookAsync(request.CookbookId, cancellationToken);
        var library = await recipes.ListAllPlainAsync(cancellationToken);
        recipeValidation.PageNotInLibrary(transformation.SourceAddress(url), library);

        var reader = transformation.PageReader(url);
        var page = await web.FetchAsync(reader.PageToFetch(url), cancellationToken);
        var text = transformation.ReadPage(reader, url, page, await WordsAsync(cancellationToken));
        recipeValidation.Recipe(text);
        recipeValidation.NameNotInLibrary(text, library);

        var recipe = new Recipe { CookbookIds = cookbookIds };
        transformation.ApplyText(text, recipe, clock.GetUtcNow());
        await recipes.SaveAsync(recipe, cancellationToken);
        await RequestImagesAsync(recipe, transformation.PhotoAlternates(text, recipe));
        await messages.CommitAsync(cancellationToken, Added([recipe.Id]));
        return new WebImportResponse(recipe.ToResponse([], null, recipeHealth.Issues(recipe), cookbookNames: await cookbooks.CookbookNamesAsync(cancellationToken)), reader.Name);
    }

    public async Task<WebImportResponse> ImportFromWebAsync(string url, string? cookbookName, CancellationToken cancellationToken) =>
        await ImportFromWebAsync(new WebRecipeRequest(url, await recipeValidation.CookbookNamedAsync(cookbookName, cancellationToken)), cancellationToken);

    public async Task<WebImportResponse> ReimportAsync(Guid id, CancellationToken cancellationToken)
    {
        var recipe = recipeValidation.Active(await recipeValidation.RecipeAsync(id, cancellationToken));
        var url = recipeValidation.PageToReimport(recipe);
        var reader = transformation.PageReader(url);
        var page = await web.FetchAsync(reader.PageToFetch(url), cancellationToken);
        var text = transformation.ReadPage(reader, url, page, await WordsAsync(cancellationToken));
        recipeValidation.Recipe(text);
        var library = await recipes.ListAllPlainAsync(cancellationToken);
        recipeValidation.NameFreeFor(recipe, text, library);
        recipeValidation.PageFreeFor(recipe, text, library);

        transformation.ApplyPageAgain(text, recipe, clock.GetUtcNow());
        await recipes.SaveAsync(recipe, cancellationToken);
        await RequestImagesAsync(recipe, transformation.PhotoAlternates(text, recipe));
        await messages.CommitAsync(cancellationToken, new RecipeChanged(recipe.Id));
        var response = await recipe.ResponseAsync(recipeHealth.Issues(recipe), favourites, reviews, suggestions, cookbooks, cancellationToken);
        return new WebImportResponse(response, reader.Name);
    }

    public async Task<RecipePhotoResponse> ReadRecipePhotoAsync(RecipePhotoRequest request, CancellationToken cancellationToken)
    {
        (await featureSettings.GetFeaturesAsync(cancellationToken)).RequireAiTools();
        var photos = recipeValidation.RecipePhotos(request.Photos);
        var model = (await aiSettings.GetAiAsync(cancellationToken)).ModelFor(AiTask.RecipeFromPhoto);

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
            recipeValidation.Recipe(text);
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
            recipeValidation.RoomForImage(recipe);
            contentType = recipeValidation.Image(data);
        }
        catch (RuleViolationException)
        {
            return null;
        }

        var image = recipe.AddUploadedImage(contentType, clock.GetUtcNow());
        return new RecipeImageFile(image.Id, contentType, data);
    }

    /// <summary>
    /// Downloads a waiting photo and stores it. A file too large to keep, or in a format ChefBot can't show, moves on
    /// to the next of <paramref name="alternates"/>; a failed download stops, so the cover isn't swapped for a passing fault.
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
                if (recipeValidation.ImageTooLarge(data))
                {
                    reasons.Add($"{url} is larger than {RecipeValidationEngine.MaxImageBytes / 1024 / 1024} MB.");
                    continue;
                }

                var contentType = recipeValidation.Image(data);
                await recipes.SaveImageFileAsync(new RecipeImageFile(image.Id, contentType, data), cancellationToken);
                image.ContentType = contentType;
                image.SourceUrl = url;
                return null;
            }
            catch (RuleViolationException exception)
            {
                reasons.Add($"{url}: {exception.Message}");
            }
            catch (RecipeSourceException exception)
            {
                reasons.Add(exception.Message);
                break;
            }
        }

        return reasons;
    }

    /// <summary>Asks for the recipe's photos, with any alternates by address, to be downloaded once this change is saved.</summary>
    private async Task RequestImagesAsync(Recipe recipe, IReadOnlyDictionary<string, IReadOnlyList<string>>? alternates = null)
    {
        if (recipe.PendingImages().Count > 0)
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
}
