using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.ResourceAccess.Persistence;

/// <summary>
/// Copies MealPlanEntity to and from MealPlan. Hand-written because meals that follow the same recipe share one copy
/// of it, and each meal and shopping row needs its parent's id; the leaf rows are mapped by their generated mappings.
/// </summary>
internal static class MealPlanEntityMapping
{
    public static MealPlan ToContract(this MealPlanEntity entity)
    {
        // Meals that follow the same recipe share one copy of it, as they share one row.
        var recipes = entity.Meals
            .Where(meal => meal.Recipe is not null)
            .Select(meal => meal.Recipe!)
            .DistinctBy(recipe => recipe.Id)
            .ToDictionary(recipe => recipe.Id, recipe => recipe.ToContract());

        return new MealPlan
        {
            Id = entity.Id,
            WeekStart = entity.WeekStart,
            Status = entity.Status,
            CreatedAt = entity.CreatedAt,
            StyleName = entity.StyleName,
            LeftoverLunches = entity.LeftoverLunches,
            People = entity.People,
            Meals = entity.Meals.Select(meal => new PlannedMeal
            {
                Id = meal.Id,
                Date = meal.Date,
                Slot = meal.Slot,
                RecipeId = meal.RecipeId,
                Recipe = meal.RecipeId is Guid id ? recipes.GetValueOrDefault(id) : null,
                Title = meal.Title,
                Portions = meal.Portions,
                PortionsChosen = meal.PortionsChosen,
                IsOptional = meal.IsOptional,
                LeftoverOfMealId = meal.LeftoverOfMealId,
                Status = meal.Status,
                CustomIngredients = meal.CustomIngredients.Select(i => i.ToContract()).ToList(),
            }).ToList(),
            ShoppingItems = entity.ShoppingItems.Select(item => item.ToContract()).ToList(),
        };
    }

    public static MealPlanEntity ToEntity(this MealPlan plan) => new()
    {
        Id = plan.Id,
        WeekStart = plan.WeekStart,
        Status = plan.Status,
        CreatedAt = plan.CreatedAt,
        StyleName = plan.StyleName,
        LeftoverLunches = plan.LeftoverLunches,
        People = plan.People,
        Meals = plan.Meals.Select(meal => new PlannedMealEntity
        {
            Id = meal.Id,
            MealPlanId = plan.Id,
            Date = meal.Date,
            Slot = meal.Slot,
            RecipeId = meal.RecipeId,
            Title = meal.Title,
            Portions = meal.Portions,
            PortionsChosen = meal.PortionsChosen,
            IsOptional = meal.IsOptional,
            LeftoverOfMealId = meal.LeftoverOfMealId,
            Status = meal.Status,
            CustomIngredients = meal.CustomIngredients.Select(i => InMeal(i.ToEntity(), meal.Id)).ToList(),
        }).ToList(),
        ShoppingItems = plan.ShoppingItems.Select(item => InPlan(item.ToEntity(), plan.Id)).ToList(),
    };

    private static PlannedMealIngredientEntity InMeal(PlannedMealIngredientEntity ingredient, Guid mealId)
    {
        ingredient.PlannedMealId = mealId;
        return ingredient;
    }

    private static ShoppingItemEntity InPlan(ShoppingItemEntity item, Guid planId)
    {
        item.MealPlanId = planId;
        return item;
    }
}
