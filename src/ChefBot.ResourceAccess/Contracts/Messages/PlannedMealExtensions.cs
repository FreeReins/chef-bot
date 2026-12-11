using ChefBot.Utilities;

namespace ChefBot.ResourceAccess.Contracts.Messages;

public static class PlannedMealExtensions
{
    extension(PlannedMeal meal)
    {
        /// <summary>True for a lunch made of a dinner's leftovers.</summary>
        public bool IsLeftover => meal.LeftoverOfMealId is not null;

        /// <summary>What goes into this meal, whichever way it is defined.</summary>
        public IReadOnlyList<IIngredientRef> Ingredients => meal.Recipe is not null ? meal.Recipe.Ingredients : meal.CustomIngredients;
    }
}
