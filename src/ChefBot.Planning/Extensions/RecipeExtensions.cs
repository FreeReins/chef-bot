using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Planning.Extensions;

internal static class RecipeExtensions
{
    /// <summary>A fresh planned meal of the recipe.</summary>
    public static PlannedMeal ToPlannedMeal(this Recipe recipe, MealSlot slot, DateOnly? date, int portions) => new()
    {
        Slot = slot,
        Date = date,
        Recipe = recipe,
        RecipeId = recipe.Id,
        Title = recipe.Name,
        Portions = portions,
    };
}
