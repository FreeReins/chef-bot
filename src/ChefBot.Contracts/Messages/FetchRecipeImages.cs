using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Command: download the photos an import found for one recipe, so ChefBot keeps its own copies. Sent after the
/// import is saved; handled by calling <see cref="Services.IRecipeImportManager.FetchImagesAsync"/>.
/// </summary>
/// <param name="RecipeId">The recipe whose photos to download.</param>
/// <param name="Alternates">
/// Other addresses for a waiting photo, by the photo's own address, tried in order when it is too large to keep. A
/// recipe page often lists the same photo in several sizes. Null or empty for none.
/// </param>
[MessageIdentity("chefbot.fetch-recipe-images.v1")]
public sealed record FetchRecipeImages(Guid RecipeId, IReadOnlyDictionary<string, IReadOnlyList<string>>? Alternates = null);
