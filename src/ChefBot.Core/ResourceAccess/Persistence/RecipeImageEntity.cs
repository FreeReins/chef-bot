using Castaway;
using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.ResourceAccess.Persistence;

[MapsTo(typeof(RecipeImage))]
internal sealed class RecipeImageEntity
{
    public Guid Id { get; set; }

    /// <summary>Set by <see cref="RecipeEntityMapping"/>, which knows the recipe.</summary>
    [MapIgnore]
    public Guid RecipeId { get; set; }

    public int Position { get; set; }

    public string? SourceUrl { get; set; }

    public string? ContentType { get; set; }
}
