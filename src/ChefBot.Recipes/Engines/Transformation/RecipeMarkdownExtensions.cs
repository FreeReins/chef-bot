using System.Text;
using System.Text.RegularExpressions;
using ChefBot.Recipes.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Recipes.Engines.Transformation;

/// <summary>
/// Writes recipes as Markdown (CommonMark), for notes apps such as Obsidian: the name as a heading, the facts in
/// italics, the ingredients as a list and the steps as a numbered list, then the notes and credits with the source as
/// a link. The recipe's own words are escaped, so a "*" or "#" in them is shown as written. Several recipes are
/// separated by a horizontal rule. It is a helper of <see cref="TransformationEngine"/>, not an engine.
/// </summary>
internal static partial class RecipeMarkdownExtensions
{
    /// <summary>The recipes, in the order given, as one Markdown file.</summary>
    public static byte[] ToMarkdownFile(this IEnumerable<Recipe> recipes) =>
        Encoding.UTF8.GetBytes(string.Join("\n---\n\n", recipes.Select(recipe => recipe.ToDocument().ToMarkdown())));

    /// <summary>One recipe as Markdown, ending with a line break.</summary>
    public static string ToMarkdown(this RecipeDocument recipe)
    {
        var parts = new List<string> { $"# {recipe.Title.EscapeMarkdown()}", $"*{recipe.Facts.EscapeMarkdown()}*" };
        if (recipe.Description is { } description)
        {
            parts.Add(description.EscapeMarkdown());
        }

        parts.Add("## Ingredients");
        // A section's heading is a paragraph of its own: right under a list item it would carry on that item.
        parts.Add(string.Join('\n', recipe.Ingredients.Select((line, index) => line.SectionHeading() is { } heading
            ? $"{(index > 0 ? "\n" : string.Empty)}**{heading.EscapeMarkdown()}**\n"
            : $"- {line.EscapeMarkdown()}")));
        if (recipe.Steps.Count > 0)
        {
            parts.Add("## Steps");
            parts.Add(string.Join('\n', recipe.NumberedSteps().Select((step, index) => step.Number is { } number
                ? $"{number}. {step.Line.EscapeMarkdown()}"
                : $"{(index > 0 ? "\n" : string.Empty)}**{step.Line.SectionHeading()!.EscapeMarkdown()}**\n")));
        }

        if (recipe.Notes is { } notes)
        {
            parts.Add("## Notes");
            parts.Add(notes.EscapeMarkdown());
        }

        var credits = new[]
        {
            recipe.YieldText is { } yieldText ? $"Makes {yieldText.EscapeMarkdown()}" : null,
            recipe.Author is { } author ? $"By {author.EscapeMarkdown()}" : null,
            recipe.SourceUrl is { } source ? $"[Source](<{source.Replace(">", "%3E", StringComparison.Ordinal)}>)" : null,
            recipe.Tags.Count > 0 ? $"Tags: {string.Join(", ", recipe.Tags).EscapeMarkdown()}" : null,
        }.OfType<string>().ToList();
        if (credits.Count > 0)
        {
            // Two trailing spaces end a line without starting a new paragraph.
            parts.Add(string.Join("  \n", credits));
        }

        return $"{string.Join("\n\n", parts.Where(part => part.Length > 0))}\n";
    }

    /// <summary>
    /// Text that Markdown shows exactly as written: its punctuation is backslash-escaped, and each line that would
    /// start a heading, list or quote has that start escaped too.
    /// </summary>
    public static string EscapeMarkdown(this string text)
    {
        var lines = text.Split('\n').Select(line =>
        {
            var escaped = Punctuation().Replace(line, @"\$0");
            escaped = MarkerStart().Replace(escaped, @"$1\$2");
            return NumberStart().Replace(escaped, @"$1\$2");
        });
        return string.Join('\n', lines);
    }

    [GeneratedRegex(@"[\\`*_\[\]<>#|~]")]
    private static partial Regex Punctuation();

    /// <summary>A "-", "+" or "=" at a line's start, which could begin a list item, a rule or a heading underline.</summary>
    [GeneratedRegex(@"^(\s*)([-+=])")]
    private static partial Regex MarkerStart();

    /// <summary>A number and "." or ")" at a line's start, as "1. " begins a numbered list.</summary>
    [GeneratedRegex(@"^(\s*\d+)([.)])(?=\s|$)")]
    private static partial Regex NumberStart();
}
