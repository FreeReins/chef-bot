using Castaway;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

[MapsTo(typeof(AiModel))]
internal sealed class AiModelEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public AiProvider Provider { get; set; }

    public string Model { get; set; } = string.Empty;

    public string Endpoint { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public bool IsDefault { get; set; }

    public int Position { get; set; }
}
