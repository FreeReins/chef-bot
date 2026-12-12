using ChefBot.Planning.Engines;
using ChefBot.Planning.Engines.Contracts;
using ChefBot.Planning.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Planning.Managers;

/// <summary>
/// Reads what plans are made from: the pantry, the plan styles, and everything a week is drafted from. Only reads,
/// for <see cref="PlanManager"/> and <see cref="PlanViewManager"/>; it never saves or publishes.
/// </summary>
internal sealed class PlanInputs(
    IPlanAccess plans,
    IRecipeAccess recipes,
    IPantryAccess pantry,
    IFavouriteAccess favourites,
    ICookbookAccess cookbooks,
    IAdvancedSettingsAccess advancedSettings,
    IPlannerSettingsAccess plannerSettings,
    IPlanStyleAccess planStyleSettings,
    IKnownPlanStyleAccess knownStyles,
    PlanValidationEngine planValidation,
    PlannerOptions options,
    TimeProvider clock)
{
    public async Task<PantrySnapshot> SnapshotAsync(CancellationToken cancellationToken) =>
        (await pantry.ListAsync(cancellationToken)).ToPantrySnapshot(clock.Today(), (await advancedSettings.GetAdvancedAsync(cancellationToken)).ExpiringSoonDays);

    /// <summary>The style with this id, or else the household's default: its default style, then the first starter style.</summary>
    public async Task<PlanStyle> StyleAsync(Guid? id, CancellationToken cancellationToken)
    {
        var saved = await planStyleSettings.ListPlanStylesAsync(cancellationToken);
        return planValidation.StyleWithId(saved, knownStyles.All(), id) ?? DefaultStyle(saved);
    }

    /// <summary>The saved style with this name, as when a plan is made again; the default style when it has gone.</summary>
    public async Task<PlanStyle> StyleNamedAsync(string name, CancellationToken cancellationToken)
    {
        var saved = await planStyleSettings.ListPlanStylesAsync(cancellationToken);
        return saved.Concat(knownStyles.All()).FirstOrDefault(style => string.Equals(style.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? DefaultStyle(saved);
    }

    /// <summary>
    /// Everything the planning engine needs to draft a week: the library, its fans, what was planned lately, the
    /// pantry and the settings. <paramref name="restaging"/> says the week already has a plan being replaced.
    /// </summary>
    public async Task<PlanRequest> DraftRequestAsync(
        DateOnly weekStart, PantrySnapshot stock, bool restaging, bool favorPantry, PlanStyle style, IReadOnlyList<PlannedMeal> kept,
        CancellationToken cancellationToken)
    {
        var planner = await plannerSettings.GetPlannerAsync(cancellationToken);
        var advanced = await advancedSettings.GetAdvancedAsync(cancellationToken);
        var library = await recipes.ListActiveAsync(cancellationToken);
        var fans = (await favourites.ListForRecipesAsync(library.Select(recipe => recipe.Id).ToList(), cancellationToken))
            .GroupBy(favourite => favourite.RecipeId)
            .ToDictionary(group => group.Key, group => group.Count());
        return new PlanRequest(
            weekStart,
            library,
            await plans.RecipeIdsPlannedAsync(weekStart.AddDays(-advanced.AvoidRepeatDays), weekStart, cancellationToken),
            stock,
            clock.GetUtcNow(),
            // Staging the same week again should offer something different.
            Seed: restaging ? Random.Shared.Next() : null,
            PantryBoost: favorPantry ? options.Weights.RegeneratePantryBoost : 1,
            Style: style,
            Kept: kept,
            Fans: fans,
            People: planner.People,
            MaxLeftoverDays: planner.MaxLeftoverDays,
            PerishableWithinDays: advanced.PerishableWithinDays,
            CookbookNames: (await cookbooks.ListAsync(cancellationToken)).ToDictionary(cookbook => cookbook.Id, cookbook => cookbook.Name));
    }

    private PlanStyle DefaultStyle(IReadOnlyList<PlanStyle> saved) =>
        saved.FirstOrDefault(style => style.IsDefault) ?? saved.FirstOrDefault() ?? knownStyles.All().FirstOrDefault() ?? PlanStyle.Classic();
}
