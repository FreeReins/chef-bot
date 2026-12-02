using ChefBot.Core.Managers.Contracts.Messages;
using ChefBot.Core.ResourceAccess.Contracts.Messages;
using ChefBot.Core.Utilities;

namespace ChefBot.Core.Engines;

/// <content>Checks on plans and their meals: staging a week, replacing and moving meals, shopping for a plan.</content>
internal sealed partial class ValidationEngine
{
    /// <summary>Checks a week can be staged, and returns the plan it would replace, if any.</summary>
    public async Task<MealPlan?> WeekToStageAsync(DateOnly weekStart, bool replace, CancellationToken cancellationToken)
    {
        Rule.Require(weekStart.DayOfWeek == DayOfWeek.Sunday, "A plan's week must start on a Sunday.");

        var existing = await plans.FindByWeekAsync(weekStart, cancellationToken);
        Rule.NoConflict(
            existing is { Status: PlanStatus.Confirmed } && !replace,
            $"The week of {weekStart:yyyy-MM-dd} is already confirmed. Pass replace to start it over.");

        return existing;
    }

    public static void CanBePlanned(Recipe recipe)
    {
        Rule.Require(!recipe.IsArchived, $"{recipe.Name} has been archived and can't be planned.");
    }

    public static void ReplaceRequest(ReplaceMealRequest request)
    {
        Rule.Require(
            request is { RecipeId: not null, Custom: null } or { RecipeId: null, Custom: not null },
            "Send either recipeId or custom, but not both.");
    }

    /// <summary>The most servings a meal added from a recipe's page can be made for.</summary>
    public const int MaxServings = 50;

    /// <summary>
    /// Checks a recipe can be added to a week: the week starts on a Sunday, the day falls inside it, only snacks,
    /// sweets and drinks go without a day, and the servings are sensible.
    /// </summary>
    public static void AddMeal(AddMealRequest request)
    {
        Rule.Require(request.WeekStart.DayOfWeek == DayOfWeek.Sunday, "A plan's week must start on a Sunday.");

        Rule.Require(Enum.IsDefined(request.Slot), "Choose which meal to add it as: breakfast, lunch, dinner, snack, sweet or drink.");

        Rule.Require(
            request.Date is not null || request.Slot is not (MealSlot.Breakfast or MealSlot.Lunch or MealSlot.Dinner),
            $"Choose a day for this {request.Slot.ToString().ToLowerInvariant()}.");

        Rule.Require(
            request.Date is not (DateOnly date) || date >= request.WeekStart && date <= WeekLayout.WeekEnd(request.WeekStart),
            "Choose a day inside the plan's week.");

        Rule.Require(request.Servings is not (< 1 or > MaxServings), $"Make it for between 1 and {MaxServings} servings.");
    }

    /// <summary>Checks the meal a recipe is swapped in for is the one in the chosen slot, and returns it.</summary>
    public static PlannedMeal MealToReplace(MealPlan plan, Guid mealId, AddMealRequest request)
    {
        var meal = Meal(plan, mealId);
        Rule.NoConflict(
            meal.Slot != request.Slot || meal.Date != request.Date,
            $"{meal.Title} has moved since you chose it. Look at the plan again and choose where to add the recipe.");

        return meal;
    }

    public static void CustomMeal(string? title, IReadOnlyCollection<PlannedMealIngredient> ingredients)
    {
        Rule.Require(
            !string.IsNullOrWhiteSpace(title) && ingredients.Count != 0,
            "A custom meal needs a title and at least one ingredient.");
    }

    /// <summary>Purchases are recorded against the working plan only.</summary>
    public static void CanShopFor(MealPlan plan)
    {
        Rule.NoConflict(plan.Status != PlanStatus.Confirmed, "Confirm the staged plan before recording purchases against it.");
    }

    public static void NotYetPurchased(ShoppingItem item)
    {
        Rule.NoConflict(item.IsPurchased, $"{item.DisplayName} is already marked as purchased.");
    }

    /// <summary>
    /// Checks a meal can move to <paramref name="date"/>: it is a planned dinner, breakfast or lunch of its own (leftovers
    /// follow their dinner), the day is in the plan's week, and a meal it would swap with isn't cooked or skipped yet.
    /// </summary>
    public static void CanMove(MealPlan plan, PlannedMeal meal, DateOnly date)
    {
        Rule.Require(meal.Date is not null, $"{meal.Title} can be made on any day, so it has no day to move.");

        Rule.Require(!meal.IsLeftover, "Leftover lunches follow their dinner. Move the dinner instead.");

        Rule.NoConflict(
            meal.Status != MealStatus.Planned,
            $"{meal.Title} is already marked as {meal.Status.ToString().ToLowerInvariant()}. Undo that first to move it.");

        Rule.Require(
            date >= plan.WeekStart && date <= WeekLayout.WeekEnd(plan.WeekStart),
            "Meals can only move to another day of the same week.");

        var other = plan.Meals.FirstOrDefault(other => other.Id != meal.Id && other.Slot == meal.Slot && other.Date == date && !other.IsLeftover);
        Rule.NoConflict(
            other is not null && other.Status != MealStatus.Planned,
            $"{other?.Title} on that day is already marked as {other?.Status.ToString().ToLowerInvariant()}, so the two can't swap.");
    }
}
