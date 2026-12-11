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

namespace ChefBot.Recipes.Managers;

/// <inheritdoc cref="IRecipeSuggestionManager"/>
internal sealed class RecipeSuggestionManager(
    IRecipeAccess recipes,
    IAiAccess ai,
    IFavouriteAccess favourites,
    IReviewAccess reviews,
    IRecipeSuggestionAccess suggestions,
    ICookbookAccess cookbooks,
    IAiSettingsAccess aiSettings,
    IMessageAccess messages,
    TransformationEngine transformation,
    ValidationEngine validation,
    RecipeHealthEngine recipeHealth,
    AiModelEngine aiModels,
    TimeProvider clock) : IRecipeSuggestionManager
{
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
        var suggestion = await suggestions.FindAsync(recipe.Id, cancellationToken);
        if (suggestion is not { Status: RecipeSuggestionStatus.Waiting })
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
        var recipe = await recipes.FindAsync(command.RecipeId, cancellationToken);
        if (recipe is not { IsArchived: false } || recipeHealth.Gaps(recipe).Count == 0)
        {
            return false;
        }

        var suggestion = await suggestions.FindAsync(recipe.Id, cancellationToken);
        if (suggestion?.BasedOn == recipe.SuggestionFingerprint())
        {
            return false;
        }

        var model = aiModels.ModelFor(AiTask.RecipeDetails, await aiSettings.GetAiAsync(cancellationToken));
        await SuggestAsync(recipe, model, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return true;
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
