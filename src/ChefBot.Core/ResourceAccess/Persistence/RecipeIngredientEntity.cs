using Castaway;
using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.ResourceAccess.Persistence;

[MapsTo(typeof(RecipeIngredient))]
internal sealed class RecipeIngredientEntity
{
    public Guid Id { get; set; }

    /// <summary>Set by <see cref="RecipeEntityMapping"/>, which knows the recipe.</summary>
    [MapIgnore]
    public Guid RecipeId { get; set; }

    public int Position { get; set; }

    public string Key { get; set; } = string.Empty;

    public string? CatalogName { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public decimal? Quantity { get; set; }

    public string Unit { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public string? Note { get; set; }
}
