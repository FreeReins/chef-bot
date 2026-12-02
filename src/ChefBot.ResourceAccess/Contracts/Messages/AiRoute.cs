using ChefBot.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>A task that uses a model other than the default.</summary>
public sealed class AiRoute
{
    public AiTask Task { get; set; }

    public Guid ModelId { get; set; }
}
