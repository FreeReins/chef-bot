using AngleSharp.Dom;
using ChefBot.Recipes.Engines.Contracts;
using ChefBot.Recipes.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Recipes.Engines.Transformation.Sites;

/// <summary>
/// Reads Bon Appétit recipes. Their schema.org data lists every ingredient in one list, but the page splits them
/// into parts such as "Cookies" and "Glaze and Assembly". Each part's heading is put back before its first ingredient as a
/// heading line ("Cookies:"), so the recipe shows which ingredients go where.
/// </summary>
internal sealed class BonAppetitPage(SchemaRecipe schema) : IRecipePageReader
{
    public string Name => "Bon Appétit";

    public bool Handles(Uri url) =>
        url.Host.Equals("bonappetit.com", StringComparison.OrdinalIgnoreCase)
        || url.Host.EndsWith(".bonappetit.com", StringComparison.OrdinalIgnoreCase);

    public RecipeText? Read(Uri url, IDocument page, ClassifierWords words)
    {
        if (schema.FromPage(page, words) is not { } recipe)
        {
            return null;
        }

        return page.QuerySelector("[data-testid='IngredientList']") is { } list && WithHeadings(list, recipe.Ingredients) is { } lines
            ? recipe with { Ingredients = lines }
            : recipe;
    }

    /// <summary>
    /// The ingredient lines with the list's headings put in. The page writes each ingredient as its amount in a
    /// <c>p</c> and the rest in the <c>div</c> after it, and each heading as an <c>h3</c> before its part's first
    /// ingredient. Null when the page has no headings, or its ingredients don't line up one for one with the lines.
    /// </summary>
    private static List<string>? WithHeadings(IElement list, IReadOnlyList<string> ingredients)
    {
        var lines = new List<string>();
        var count = 0;
        var headings = 0;
        foreach (var element in list.QuerySelectorAll("*"))
        {
            if (element.LocalName == "h3" && SchemaRecipe.PageText(element.TextContent)?.TrimEnd(':').Trim() is { Length: > 0 } heading
                && $"{heading}:".SectionHeading() is not null)
            {
                lines.Add($"{heading}:");
                headings++;
            }
            else if (element.LocalName == "div" && element.PreviousElementSibling?.LocalName == "p")
            {
                if (count == ingredients.Count)
                {
                    return null;
                }

                lines.Add(ingredients[count++]);
            }
        }

        return headings > 0 && count == ingredients.Count ? lines : null;
    }
}
