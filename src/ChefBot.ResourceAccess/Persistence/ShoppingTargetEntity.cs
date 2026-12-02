using Castaway;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

[MapsTo(typeof(ShoppingTarget))]
internal sealed class ShoppingTargetEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public ShoppingTargetKind Kind { get; set; }

    public string Url { get; set; } = string.Empty;

    public string Token { get; set; } = string.Empty;

    public string List { get; set; } = string.Empty;

    public int Position { get; set; }
}
