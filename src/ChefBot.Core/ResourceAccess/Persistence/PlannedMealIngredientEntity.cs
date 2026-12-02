using Castaway;
using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.ResourceAccess.Persistence;

[MapsTo(typeof(PlannedMealIngredient))]
internal sealed class PlannedMealIngredientEntity
{
    public Guid Id { get; set; }

    /// <summary>Set by <see cref="MealPlanEntityMapping"/>, which knows the meal.</summary>
    [MapIgnore]
    public Guid PlannedMealId { get; set; }

    public string Key { get; set; } = string.Empty;

    public string? CatalogName { get; set; }

    public string DisplayName { get; set; } = string.Empty;
}
