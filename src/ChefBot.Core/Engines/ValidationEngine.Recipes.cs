using ChefBot.Core.ResourceAccess.Contracts.Messages;
using ChefBot.Core.Utilities;

namespace ChefBot.Core.Engines;

/// <content>Checks on recipes, their web pages and their photos.</content>
internal sealed partial class ValidationEngine
{
    public static void Recipe(RecipeText recipe)
    {
        Rule.Require(!string.IsNullOrWhiteSpace(recipe.Name), "A recipe needs a name.");

        Rule.Require(recipe.Servings is not (<= 0m), "Servings must be more than zero.");

        Rule.Require((recipe.Ingredients ?? []).Any(line => !string.IsNullOrWhiteSpace(line)), "A recipe needs at least one ingredient.");

        foreach (var (minutes, label) in new[] { (recipe.PrepMinutes, "Prep time"), (recipe.CookMinutes, "Cook time"), (recipe.TotalMinutes, "Total time") })
        {
            Rule.Require(minutes is not (< 0 or > MaxMinutes), $"{label} must be between 0 and {MaxMinutes} minutes (a week).");
        }

        Rule.Require(
            string.IsNullOrWhiteSpace(recipe.SourceUrl) || WebAddress.IsHttp(recipe.SourceUrl.Trim()),
            "The source link must be a full web address starting with http:// or https://.");
    }

    /// <summary>
    /// The address of a recipe page to import. An address typed without <c>https://</c>, such as
    /// <c>example.com/soup</c>, gets it added.
    /// </summary>
    public static Uri RecipePageAddress(string? url)
    {
        var trimmed = url?.Trim() ?? string.Empty;
        if (trimmed.Length > 0 && !trimmed.Contains("://", StringComparison.Ordinal))
        {
            trimmed = "https://" + trimmed;
        }

        var address = WebAddress.IsHttp(trimmed) && Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) && parsed.Host.Contains('.')
            ? parsed
            : null;
        return address.OrRuleViolation("Enter the full address of a recipe page, such as https://example.com/recipes/soup.");
    }

    /// <summary>Refuses a page the library already has a recipe from, archived ones included, before it is downloaded.</summary>
    public static void PageNotInLibrary(string sourceUrl, IEnumerable<Recipe> library)
    {
        var same = library.FirstOrDefault(existing => SamePage(existing.SourceUrl, sourceUrl));
        Rule.NoConflict(same is not null, $"That page is already in your recipes{Archived(same)} as {same?.Name}, so nothing was added.");
    }

    /// <summary>Refuses a recipe whose name the library already has, archived ones included, as file imports do.</summary>
    public static void NameNotInLibrary(RecipeText recipe, IEnumerable<Recipe> library)
    {
        var same = library.FirstOrDefault(existing => existing.Name.Equals(recipe.Name.Trim(), StringComparison.OrdinalIgnoreCase));
        Rule.NoConflict(
            same is not null,
            $"{same?.Name} is already in your recipes{Archived(same)}, so nothing was added. Rename that one to import this.");
    }

    /// <summary>Checks a photo's bytes and says what kind of image it is, judged from the bytes, not the file name.</summary>
    /// <returns>The image's media type, such as image/jpeg.</returns>
    public static string Image(byte[]? data)
    {
        Rule.Require(data is { Length: > 0 }, "That image is empty. Choose a photo file and try again.");

        Rule.Require(data.Length <= MaxImageBytes, $"That image is larger than {MaxImageBytes / 1024 / 1024} MB. Choose a smaller one.");

        return ImageFormat.Detect(data)
            .OrRuleViolation("That file isn't a photo ChefBot can show. Choose a JPEG, PNG, WebP or GIF image.");
    }

    /// <summary>Checks photos of a recipe to read: one to <see cref="MaxRecipePhotos"/> images ChefBot can show.</summary>
    /// <returns>The photos with their media types, in order.</returns>
    public static IReadOnlyList<AiImage> RecipePhotos(IReadOnlyList<byte[]>? photos)
    {
        Rule.Require(photos is { Count: > 0 }, "Choose a photo of the recipe first.");

        Rule.Require(photos.Count <= MaxRecipePhotos, $"Choose up to {MaxRecipePhotos} photos: the pages of one recipe.");

        return photos.Select(photo => new AiImage(photo, Image(photo))).ToList();
    }

    /// <summary>Checks the recipe has room for one more photo.</summary>
    public static void RoomForImage(Recipe recipe)
    {
        Rule.Require(
            recipe.Images.Count < MaxImagesPerRecipe,
            $"A recipe can have up to {MaxImagesPerRecipe} photos. Remove one before adding another.");
    }

    /// <summary>The recipe's photo with that id.</summary>
    public static RecipeImage ImageOn(Recipe recipe, Guid imageId) =>
        recipe.Images.FirstOrDefault(image => image.Id == imageId)
            .OrNotFound($"{recipe.Name} has no photo with id {imageId}.");
}
