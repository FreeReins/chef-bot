using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// Looks at plans without changing them: the current and open plans, what a plan needs and where each ingredient
/// comes from, and replacements to suggest for a meal. It also publishes what a plan needs for a reminder, which
/// changes nothing stored. Changes go through <see cref="IPlanManager"/>.
/// </summary>
public interface IPlanViewManager
{
    /// <summary>The plan for this week, or else the next upcoming one.</summary>
    Task<PlanResponse> GetCurrentAsync(CancellationToken cancellationToken);

    Task<PlanResponse> GetAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>Every plan whose week hasn't ended, earliest first: this week's and any staged for later weeks.</summary>
    Task<IReadOnlyList<PlanSummaryResponse>> ListOpenAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Publishes <see cref="PlanNeedsWorkedOut"/> for a queued reminder: what the plan covering its day, or the next
    /// one coming, still needs.
    /// </summary>
    Task PublishNeedsForReminderAsync(SendReminder command, CancellationToken cancellationToken);

    /// <summary>What the plan needs, where each ingredient comes from, and what the pantry holds.</summary>
    Task<IngredientsResponse> GetIngredientsAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>Suggests replacements for a meal: recipes that use the pantry, and creative ideas for lunch and dinner.</summary>
    Task<AlternativesResponse> GetAlternativesAsync(Guid planId, Guid mealId, int recipeLimit, int creativeCount, CancellationToken cancellationToken);
}
