using Castaway;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

/// <summary>A task sent to a model other than the default; one row per task.</summary>
[MapsTo(typeof(AiRoute))]
internal sealed class AiRouteEntity
{
    public AiTask Task { get; set; }

    public Guid ModelId { get; set; }
}
