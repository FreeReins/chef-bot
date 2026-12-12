using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Planning.Engines;
using ChefBot.Planning.Mapping;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Planning.Managers;

/// <inheritdoc cref="IPlanViewManager"/>
internal sealed class PlanViewManager(
    IPlanAccess plans,
    IRecipeAccess recipes,
    IPantryAccess pantry,
    IAdvancedSettingsAccess advancedSettings,
    IMessageAccess messages,
    ShoppingEngine shopping,
    SuggestionEngine suggestions,
    PlanValidationEngine planValidation,
    PlanInputs inputs,
    IngredientCatalog catalog,
    TimeProvider clock) : IPlanViewManager
{
    public async Task<PlanResponse> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var plan = (await plans.FindCurrentAsync(clock.Today(), cancellationToken))
            .OrNotFound("There is no plan for this week or a later one yet. Stage one to get started.");
        return plan.ToResponse([]);
    }

    public async Task<PlanResponse> GetAsync(Guid planId, CancellationToken cancellationToken) =>
        (await planValidation.PlanAsync(planId, cancellationToken)).ToResponse([]);

    public async Task<IReadOnlyList<PlanSummaryResponse>> ListOpenAsync(CancellationToken cancellationToken) =>
        (await plans.ListOpenAsync(clock.Today(), cancellationToken)).Select(plan => plan.ToSummary()).ToList();

    public async Task<AlternativesResponse> GetAlternativesAsync(
        Guid planId, Guid mealId, int recipeLimit, int creativeCount, CancellationToken cancellationToken)
    {
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        var meal = planValidation.Meal(plan, mealId);
        var library = await recipes.ListActiveAsync(cancellationToken);
        var found = suggestions.ForMeal(plan, meal, library, await inputs.SnapshotAsync(cancellationToken), recipeLimit, creativeCount, Random.Shared);
        return found.ToResponse(meal);
    }

    public async Task PublishNeedsForReminderAsync(SendReminder command, CancellationToken cancellationToken)
    {
        var plan = await plans.FindCurrentAsync(command.On, cancellationToken);
        IReadOnlyList<string> keys = plan is null ? [] : shopping.IngredientKeysStillNeeded(plan);
        await messages.CommitAsync(cancellationToken, new PlanNeedsWorkedOut(command.Type, command.On, keys));
    }

    public async Task<IngredientsResponse> GetIngredientsAsync(Guid planId, CancellationToken cancellationToken)
    {
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        var today = clock.Today();
        var expiringSoonDays = (await advancedSettings.GetAdvancedAsync(cancellationToken)).ExpiringSoonDays;
        var overview = shopping.BuildOverview(plan, await pantry.ListAsync(cancellationToken), today, expiringSoonDays);
        return overview.ToResponse(today, expiringSoonDays, catalog);
    }
}
