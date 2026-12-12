using ChefBot.Contracts.Messages;

namespace ChefBot.Planning.Extensions;

internal static class MealSlotExtensions
{
    /// <summary>
    /// The portions a fresh meal is made in: one for each person at breakfast, lunch and dinner. Snacks, sweets and
    /// drinks are made once, as the recipe is written.
    /// </summary>
    public static int PortionsFor(this MealSlot slot, int people) =>
        slot is MealSlot.Breakfast or MealSlot.Lunch or MealSlot.Dinner ? people : 0;
}
