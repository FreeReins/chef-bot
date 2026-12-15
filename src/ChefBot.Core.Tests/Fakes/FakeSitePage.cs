using AngleSharp.Dom;
using ChefBot.Recipes.Engines.Contracts;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Fakes;

/// <summary>
/// A site reader shaped like a real one: for fussy.example it fetches the print version, starts from the page's
/// schema.org data and takes the ingredients from the HTML, where that site writes them properly.
/// </summary>
internal sealed class FakeSitePage(SchemaRecipe schema) : IRecipePageReader
{
    public string Name => "Fussy Example";

    public bool Handles(Uri url) => url.Host.EndsWith("fussy.example", StringComparison.OrdinalIgnoreCase);

    public Uri PageToFetch(Uri url) => new(url, url.AbsolutePath.TrimEnd('/') + "/print");

    public RecipeText? Read(Uri url, IDocument page, ClassifierWords words)
    {
        if (schema.FromPage(page, words) is not { } recipe)
        {
            return null;
        }

        var ingredients = page.QuerySelectorAll("li.ingredient").Select(item => item.TextContent.Trim()).ToList();
        return recipe with { Ingredients = ingredients };
    }
}
