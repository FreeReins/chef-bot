using System.Globalization;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Recipes.Engines.Transformation;

internal static class RecipeDocumentExtensions
{
    /// <summary>The parts of a stored recipe. Blank text counts as missing.</summary>
    public static RecipeDocument ToDocument(this Recipe recipe)
    {
        var facts = new List<string> { $"Serves {recipe.Servings.ToString("0.##", CultureInfo.InvariantCulture)}" };
        foreach (var (label, minutes) in new[] { ("Prep", recipe.PrepMinutes), ("Cook", recipe.CookMinutes), ("Total", recipe.TotalMinutes) })
        {
            if (minutes is > 0)
            {
                facts.Add($"{label} {Duration(minutes.Value)}");
            }
        }

        return new RecipeDocument(
            recipe.Name.Trim(),
            string.Join(" · ", facts),
            Tidy(recipe.Description),
            recipe.Ingredients.OrderBy(line => line.Position)
                .Select(line => string.IsNullOrWhiteSpace(line.Text) ? line.DisplayName.Trim() : line.Text.Trim())
                .Where(line => line.Length > 0)
                .ToList(),
            recipe.Instructions.Select(step => step.Trim()).Where(step => step.Length > 0).ToList(),
            Tidy(recipe.Notes),
            Tidy(recipe.YieldText),
            Tidy(recipe.Author),
            Tidy(recipe.SourceUrl),
            recipe.Tags.Select(tag => tag.Trim()).Where(tag => tag.Length > 0).ToList());
    }

    /// <summary>Minutes in words, as the web page shows them: "1 h 30 min", "2 h", "45 min".</summary>
    private static string Duration(int minutes)
    {
        var hours = minutes / 60;
        var rest = minutes % 60;
        return string.Join(' ', new[] { hours > 0 ? $"{hours} h" : null, rest > 0 ? $"{rest} min" : null }.OfType<string>());
    }

    private static string? Tidy(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
}
