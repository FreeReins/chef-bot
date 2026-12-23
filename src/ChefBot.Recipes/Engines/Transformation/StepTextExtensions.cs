using System.Text.RegularExpressions;

namespace ChefBot.Recipes.Engines.Transformation;

/// <summary>
/// Splits a recipe's step text into steps, one per line, but puts back together what a site only wrapped: a sentence
/// carried onto the next line ("halfway\nthrough") and an aside such as "Do Ahead:" or "Note:" under its step.
/// </summary>
internal static partial class StepTextExtensions
{
    /// <summary>The steps in some text: its lines, trimmed and without blanks, with wrapped lines joined.</summary>
    public static IEnumerable<string> StepLines(this string text)
    {
        var steps = new List<string>();
        var afterBlank = false;
        foreach (var line in text.Split('\n').Select(line => line.Trim()))
        {
            if (line.Length == 0)
            {
                afterBlank = true;
                continue;
            }

            if (steps.Count > 0 && (Aside().IsMatch(line) || (!afterBlank && Continues(steps[^1], line))))
            {
                steps[^1] = $"{steps[^1]} {line}";
            }
            else
            {
                steps.Add(line);
            }

            afterBlank = false;
        }

        return steps;
    }

    /// <summary>True when the line carries on the sentence before it rather than starting a step or list item.</summary>
    private static bool Continues(string previous, string line) =>
        !SentenceEnd().IsMatch(previous) && !ListItem().IsMatch(line)
        && (char.IsLower(line[0]) || previous.EndsWith(','));

    [GeneratedRegex(@"[.!?:;][""'”’)\]]*$")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"^(?:\d+[.)]|[-*•·–—]|step\s+\d+\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ListItem();

    [GeneratedRegex(@"^(?:(?:do|make)[\s-]+ahead|(?:cook'?s\s+)?notes?|tips?)\s*:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Aside();
}
