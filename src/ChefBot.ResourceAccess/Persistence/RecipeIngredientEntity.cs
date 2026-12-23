using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

[MapsTo(typeof(RecipeIngredient))]
internal sealed class RecipeIngredientEntity
{
    public Guid Id { get; set; }

    /// <summary>The recipe's id, filled when the row is mapped as part of its recipe.</summary>
    [MapFromParent(nameof(RecipeEntity.Id))]
    public Guid RecipeId { get; set; }

    public int Position { get; set; }

    public string Key { get; set; } = string.Empty;

    public string? CatalogName { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public decimal? Quantity { get; set; }

    public string Unit { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public string? Note { get; set; }

    public string? Section { get; set; }
}
