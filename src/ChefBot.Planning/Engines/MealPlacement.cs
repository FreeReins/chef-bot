using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Planning.Engines;

/// <summary>
/// What <see cref="PlanningEngine"/> and <see cref="MealPlacementEngine"/> both need to place meals: a fresh meal of a
/// recipe, the portions it is made in, and leftover lunches following their dinners. Reads and saves nothing.
/// </summary>
internal static class MealPlacement
{
    /// <summary>
    /// Rebuilds the weekday leftover lunches from the dinners as they stand, then sizes each
    /// dinner to cover the lunches that depend on it. Lunches that were set by hand, cooked
    /// or skipped are left alone. A plan made without leftover lunches gets none. Changes <paramref name="plan"/> in place.
    /// </summary>
    /// <param name="plan">The plan to change.</param>
    /// <param name="maxLeftoverDays">A lunch only uses a dinner cooked within this many days.</param>
    public static void PlaceLeftovers(MealPlan plan, int maxLeftoverDays)
    {
        plan.Meals.RemoveAll(meal => meal is { Slot: MealSlot.Lunch, IsLeftover: true, Status: MealStatus.Planned });

        if (plan.LeftoverLunches)
        {
            var dinners = plan.Meals
                .Where(meal => meal is { Slot: MealSlot.Dinner, Date: not null, PortionsChosen: false } && meal.Status != MealStatus.Skipped)
                .OrderByDescending(meal => meal.Date)
                .ToList();

            foreach (var day in DayOfWeek.Weekdays)
            {
                var date = plan.WeekStart.DateFor(day);
                if (plan.Meals.Any(meal => meal.Slot == MealSlot.Lunch && meal.Date == date))
                {
                    continue;
                }

                var earliest = date.AddDays(-maxLeftoverDays);
                var source = dinners.FirstOrDefault(dinner => dinner.Date < date && dinner.Date >= earliest);
                if (source is not null)
                {
                    plan.Meals.Add(LeftoverOf(source, date));
                }
            }
        }

        foreach (var dinner in plan.Meals.Where(meal => meal is { Slot: MealSlot.Dinner, Status: MealStatus.Planned, PortionsChosen: false }))
        {
            var lunches = plan.Meals.Count(meal => meal.LeftoverOfMealId == dinner.Id);
            dinner.Portions = plan.People * (1 + lunches);
        }
    }

    /// <summary>
    /// The portions a fresh meal is made in: one for each person at breakfast, lunch and dinner. Snacks, sweets and
    /// drinks are made once, as the recipe is written.
    /// </summary>
    public static int PortionsFor(MealSlot slot, int people) =>
        slot is MealSlot.Breakfast or MealSlot.Lunch or MealSlot.Dinner ? people : 0;

    private static PlannedMeal LeftoverOf(PlannedMeal dinner, DateOnly date) => new()
    {
        Slot = MealSlot.Lunch,
        Date = date,
        RecipeId = dinner.RecipeId,
        Recipe = dinner.Recipe,
        Title = $"Leftovers: {dinner.Title}",
        LeftoverOfMealId = dinner.Id,
    };

    /// <summary>A fresh planned meal of <paramref name="recipe"/>.</summary>
    public static PlannedMeal ForRecipe(Recipe recipe, MealSlot slot, DateOnly? date, int portions) => new()
    {
        Slot = slot,
        Date = date,
        Recipe = recipe,
        RecipeId = recipe.Id,
        Title = recipe.Name,
        Portions = portions,
    };
}
