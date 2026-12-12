using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

[MapsTo(typeof(PlannedMealIngredient))]
internal sealed class PlannedMealIngredientEntity
{
    public Guid Id { get; set; }

    /// <summary>The meal's id, filled when the row is mapped as part of its meal.</summary>
    [MapFromParent(nameof(PlannedMealEntity.Id))]
    public Guid PlannedMealId { get; set; }

    public string Key { get; set; } = string.Empty;

    public string? CatalogName { get; set; }

    public string DisplayName { get; set; } = string.Empty;
}
