using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

[MapsTo(typeof(StagedRecipe))]
internal sealed class StagedRecipeEntity
{
    public Guid Id { get; set; }

    public Guid FeedId { get; set; }

    public string PageUrl { get; set; } = string.Empty;

    public StagedRecipeStatus Status { get; set; }

    /// <summary>The recipe read from the page as JSON; null when it had none.</summary>
    [MapWith(typeof(MappingConverters), nameof(MappingConverters.ReadRecipeText), nameof(MappingConverters.WriteRecipeText))]
    public string? Recipe { get; set; }

    public DateTimeOffset FoundAt { get; set; }
}
