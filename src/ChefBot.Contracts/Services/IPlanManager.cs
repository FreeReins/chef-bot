using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// Plans weeks and keeps each plan, its leftover lunches and its shopping list in step. Every change to a plan
/// goes through here: staging, confirming, swapping, moving or cooking meals, and recording purchases from its
/// shopping list.
/// </summary>
public interface IPlanManager
{
    /// <summary>
    /// Proposes a plan for a week in a plan style and saves it as staged. Meals listed in <see cref="StagePlanRequest.Keep"/>
    /// are carried over from the week's current plan. Publishes <see cref="PlanStaged"/>.
    /// </summary>
    Task<PlanResponse> StageAsync(StagePlanRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Rebuilds a week around what is in the pantry, typically after shopping: recipes that use food already
    /// bought count for much more, and the new shopping list only asks for what is still missing.
    /// </summary>
    Task<PlanResponse> RegenerateFromPantryAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>Removes a plan. The pantry is left as it is, so anything already bought stays on hand.</summary>
    Task ClearAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>Makes a staged plan the working plan, which opens it up for shopping.</summary>
    Task<PlanResponse> ConfirmAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>Recalculates leftovers and the shopping list, for example after the pantry was edited by hand.</summary>
    Task<PlanResponse> RefreshAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>
    /// Refreshes every plan whose week hasn't ended. Weeks not yet confirmed are first resized for the number of people
    /// plans are for; confirmed weeks keep theirs. Run after <see cref="PantryChanged"/>, <see cref="GroceryStoresChanged"/>
    /// and <see cref="PlanningSettingsChanged"/>, and at startup (<see cref="RefreshOpenPlans"/>).
    /// </summary>
    Task RefreshOpenPlansAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Stages the week the weekly schedule is due for, unless it already has a plan. Run after
    /// <see cref="ScheduledWeekDue"/>; running it again changes nothing.
    /// </summary>
    Task StageScheduledWeekAsync(DateOnly weekStart, CancellationToken cancellationToken);

    /// <summary>Replaces a meal with a recipe or a free-form meal.</summary>
    Task<PlanResponse> ReplaceMealAsync(Guid planId, Guid mealId, ReplaceMealRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Adds a recipe to a week's plan, or swaps it in for one of its meals, for a chosen number of servings. A week
    /// with no plan yet gets a staged one. The leftovers and shopping list are left to <see cref="CatchUpAsync"/>,
    /// run when <see cref="MealAdded"/> is handled, so the returned plan's shopping list may be a step behind.
    /// </summary>
    Task<PlanResponse> AddMealAsync(AddMealRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Brings a plan's leftover lunches and shopping list in line with its meals and the pantry, after a change that
    /// left that for later (<see cref="MealAdded"/>). Returns false when the plan has been removed since.
    /// </summary>
    Task<bool> CatchUpAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>
    /// Moves a dinner or breakfast to another day of its week, swapping it with a meal of the same kind already there.
    /// Leftover lunches and the shopping list follow.
    /// </summary>
    Task<PlanResponse> MoveMealAsync(Guid planId, Guid mealId, MoveMealRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Marks a meal as planned, cooked or skipped. Cooking a meal takes its ingredients out of the pantry where
    /// amounts can be compared. Undoing "cooked" does not put them back.
    /// </summary>
    Task<PlanResponse> SetMealStatusAsync(Guid planId, Guid mealId, MealStatusRequest request, CancellationToken cancellationToken);

    /// <summary>Ticks one shopping item off and puts it in the pantry with an expiration date.</summary>
    Task<PlanResponse> PurchaseAsync(Guid planId, Guid itemId, PurchaseDetails details, CancellationToken cancellationToken);

    /// <summary>
    /// Marks everything still on the plan's list as bought on the same day, together with everything added to the
    /// shopping list by hand.
    /// </summary>
    Task<PlanResponse> PurchaseAllAsync(Guid planId, PurchaseAllRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Sends a shopping item's ingredient to another store from now on, and rebuilds the shopping lists of every plan
    /// whose week hasn't ended to match.
    /// </summary>
    Task<PlanResponse> SetShoppingStoreAsync(Guid planId, Guid itemId, ShoppingStoreRequest request, CancellationToken cancellationToken);
}
