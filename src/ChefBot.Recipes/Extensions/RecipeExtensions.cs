using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Recipes.Extensions;

internal static class RecipeExtensions
{
    /// <summary>The ingredient lines as written, in order.</summary>
    public static List<string> IngredientLines(this Recipe recipe) =>
        recipe.Ingredients.OrderBy(ingredient => ingredient.Position).Select(ingredient => ingredient.Text).ToList();

    /// <summary>
    /// A fingerprint of everything suggestions are based on, so suggestions can tell when the recipe has changed since.
    /// Photos and favourites don't count.
    /// </summary>
    public static string SuggestionFingerprint(this Recipe recipe)
    {
        var text = string.Join(
            "\u001f",
            [
                recipe.Name, recipe.Course.ToString(), recipe.Servings.ToString(CultureInfo.InvariantCulture), recipe.Description ?? string.Empty,
                recipe.PrepMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                recipe.CookMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                recipe.TotalMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                recipe.YieldText ?? string.Empty, recipe.Notes ?? string.Empty,
                .. recipe.Tags, "\u001e", .. recipe.IngredientLines(), "\u001e", .. recipe.Instructions,
            ]);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32];
    }

    /// <summary>The recipe written out as text, the way the recipe form would send it.</summary>
    public static RecipeText ToRecipeText(this Recipe recipe) => new(
        recipe.Name, recipe.Course, recipe.IngredientLines(), recipe.IsSlowCooker, recipe.Servings, recipe.Description, [.. recipe.Instructions],
        recipe.PrepMinutes, recipe.CookMinutes, recipe.TotalMinutes, recipe.SourceUrl, recipe.Author, recipe.YieldText, recipe.Notes, [.. recipe.Tags]);
}
