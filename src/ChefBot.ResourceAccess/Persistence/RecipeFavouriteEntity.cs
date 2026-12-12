using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

// UserName is the person's current display name, from the users table: the accessor passes it in, and it's never stored.
[MapsTo(typeof(RecipeFavourite), Inputs = new[] { nameof(RecipeFavourite.UserName) })]
internal sealed class RecipeFavouriteEntity
{
    public Guid Id { get; set; }

    public Guid RecipeId { get; set; }

    public Guid UserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
