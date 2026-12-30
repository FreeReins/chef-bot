using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Recipes.Extensions;

internal static class RecipeExtensions
{
    /// <summary>
    /// The ingredient lines as written, in order, one per ingredient, as reading <see cref="ToRecipeText"/> again
    /// counts them: without section headings, and without a row saved before sections were kept whose line reads as
    /// one ("For the glaze:"). AI suggestions number lines this way, so a suggested amount lands on its line.
    /// </summary>
    public static List<string> IngredientLines(this Recipe recipe) =>
        recipe.Ingredients.OrderBy(ingredient => ingredient.Position).Select(ingredient => ingredient.Text).WithoutHeadings();

    /// <summary>
    /// The ingredient lines as the recipe form takes them: each section's heading ("Glaze:") before its first line, so
    /// reading them again gives the same sections.
    /// </summary>
    public static List<string> IngredientLinesWithSections(this Recipe recipe) =>
        recipe.Ingredients.OrderBy(ingredient => ingredient.Position).Select(ingredient => (ingredient.Section, ingredient.Text)).WithHeadings();

    /// <summary>
    /// A fingerprint of everything suggestions are based on, so suggestions can tell when the recipe has changed since.
    /// Photos and favourites don't count. A recipe with an ingredient row that reads as a heading, saved before sections
    /// were kept, gets a mark of its own: suggestions made back then counted that row as a line, so they are stale.
    /// </summary>
    public static string SuggestionFingerprint(this Recipe recipe)
    {
        var countsPastHeadings = recipe.Ingredients.Any(ingredient => ingredient.Text.SectionHeading() is not null);
        var text = string.Join(
            "\u001f",
            [
                recipe.Name, recipe.Course.ToString(), recipe.Servings.ToString(CultureInfo.InvariantCulture), recipe.Description ?? string.Empty,
                recipe.PrepMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                recipe.CookMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                recipe.TotalMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                recipe.YieldText ?? string.Empty, recipe.Notes ?? string.Empty,
                .. recipe.Tags, "\u001e", .. recipe.IngredientLinesWithSections(), "\u001e", .. recipe.Instructions,
                .. countsPastHeadings ? ["\u001eheadings-not-counted"] : Array.Empty<string>(),
            ]);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32];
    }

    /// <summary>The recipe written out as text, the way the recipe form would send it.</summary>
    public static RecipeText ToRecipeText(this Recipe recipe) => new(
        recipe.Name, recipe.Course, recipe.IngredientLinesWithSections(), recipe.IsSlowCooker, recipe.Servings, recipe.Description, [.. recipe.Instructions],
        recipe.PrepMinutes, recipe.CookMinutes, recipe.TotalMinutes, recipe.SourceUrl, recipe.Author, recipe.YieldText, recipe.Notes, [.. recipe.Tags]);

    /// <summary>Whether an imported photo may be added to a recipe already in the library: only when it has none.</summary>
    public static bool NeedsPhoto(this Recipe recipe) => recipe.Images.Count == 0;

    /// <summary>The recipe's photos that are waiting to be downloaded.</summary>
    public static IReadOnlyList<RecipeImage> PendingImages(this Recipe recipe) =>
        recipe.Images.Where(image => !image.IsStored && image.SourceUrl is not null).ToList();

    /// <summary>Adds an uploaded photo after the recipe's others, already stored.</summary>
    public static RecipeImage AddUploadedImage(this Recipe recipe, string contentType, DateTimeOffset now)
    {
        var image = new RecipeImage { ContentType = contentType };
        recipe.Images.Add(image);
        recipe.NumberImages();
        recipe.UpdatedAt = now;
        return image;
    }

    /// <summary>Takes a photo off a recipe. Its stored bytes go with it.</summary>
    /// <returns>False when the recipe has no photo with that id.</returns>
    public static bool RemoveImage(this Recipe recipe, Guid imageId, DateTimeOffset now)
    {
        if (recipe.Images.RemoveAll(image => image.Id == imageId) == 0) return false;
        recipe.NumberImages();
        recipe.UpdatedAt = now;
        return true;
    }

    /// <summary>Takes a tag off a recipe, however it is spelled in upper or lower case.</summary>
    /// <returns>False when the recipe has no such tag.</returns>
    public static bool RemoveTag(this Recipe recipe, string tag, DateTimeOffset now)
    {
        var unwanted = tag.Trim();
        if (recipe.Tags.RemoveAll(kept => string.Equals(kept.Trim(), unwanted, StringComparison.OrdinalIgnoreCase)) == 0) return false;
        recipe.UpdatedAt = now;
        return true;
    }

    /// <summary>Numbers the recipe's photos in their order.</summary>
    public static void NumberImages(this Recipe recipe)
    {
        for (var position = 0; position < recipe.Images.Count; position++)
        {
            recipe.Images[position].Position = position;
        }
    }
}
