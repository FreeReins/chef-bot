using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.ResourceAccess.Persistence;

/// <summary>
/// Copies RecipeFavouriteEntity to and from RecipeFavourite. Hand-written because the contract carries the person's
/// current display name, which comes from another table and is never stored.
/// </summary>
internal static class RecipeFavouriteEntityMapping
{
    public static RecipeFavourite ToContract(this RecipeFavouriteEntity entity, string userName) => new()
    {
        Id = entity.Id,
        RecipeId = entity.RecipeId,
        UserId = entity.UserId,
        CreatedAt = entity.CreatedAt,
        UserName = userName,
    };

    public static RecipeFavouriteEntity ToEntity(this RecipeFavourite favourite) => new()
    {
        Id = favourite.Id,
        RecipeId = favourite.RecipeId,
        UserId = favourite.UserId,
        CreatedAt = favourite.CreatedAt,
    };
}
