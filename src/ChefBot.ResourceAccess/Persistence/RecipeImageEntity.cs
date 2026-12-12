using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

[MapsTo(typeof(RecipeImage))]
internal sealed class RecipeImageEntity
{
    public Guid Id { get; set; }

    /// <summary>The recipe's id, filled when the row is mapped as part of its recipe.</summary>
    [MapFromParent(nameof(RecipeEntity.Id))]
    public Guid RecipeId { get; set; }

    public int Position { get; set; }

    public string? SourceUrl { get; set; }

    public string? ContentType { get; set; }
}
