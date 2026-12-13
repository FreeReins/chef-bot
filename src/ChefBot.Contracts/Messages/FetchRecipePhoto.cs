using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Command: read a recipe's web page again for its photo, when the recipe has none, and download it. Sent by
/// <see cref="Services.IRecipeImportManager.FetchMissingPhotosAsync"/>; handled by calling
/// <see cref="Services.IRecipeImportManager.FetchPhotoAsync"/>.
/// </summary>
/// <param name="RecipeId">The recipe whose photo to look for.</param>
[MessageIdentity("chefbot.fetch-recipe-photo.v1")]
public sealed record FetchRecipePhoto(Guid RecipeId);
