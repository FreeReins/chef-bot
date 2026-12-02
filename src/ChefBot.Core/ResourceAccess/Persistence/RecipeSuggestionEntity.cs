using Castaway;
using ChefBot.Core.Managers.Contracts.Messages;
using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.ResourceAccess.Persistence;

[MapsTo(typeof(RecipeSuggestion))]
internal sealed class RecipeSuggestionEntity
{
    public Guid Id { get; set; }

    public Guid RecipeId { get; set; }

    public string BasedOn { get; set; } = string.Empty;

    public string ModelName { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public RecipeSuggestionStatus Status { get; set; }

    /// <summary>The suggested changes as JSON.</summary>
    [MapWith(typeof(MappingConverters), nameof(MappingConverters.ReadChanges), nameof(MappingConverters.WriteChanges))]
    public string Changes { get; set; } = "[]";
}
