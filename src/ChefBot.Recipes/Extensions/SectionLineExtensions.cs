using System.Text.RegularExpressions;

namespace ChefBot.Recipes.Extensions;

/// <summary>
/// Recipes in parts, such as a cookie dough and its glaze. In a recipe's ingredient lines and its steps, a section's
/// heading is a line of its own, written as recipe sites and the recipe form write it: a few words ending in a colon,
/// such as "Glaze:" or "For the dressing:". The lines after it, up to the next heading, are in that section.
/// </summary>
internal static partial class SectionLineExtensions
{
    /// <summary>The longest line read as a heading rather than an ingredient or a step.</summary>
    private const int MaxHeadingLength = 60;

    /// <summary>
    /// The section a line heads ("Glaze" for "Glaze:"), or null when it is an ingredient or a step: a line that is
    /// long, starts with an amount, holds another colon or numbers a step ("Step 1:").
    /// </summary>
    public static string? SectionHeading(this string line)
    {
        var text = LeadingMarker().Replace(line.Trim(), string.Empty);
        if (text.Length < 2 || text.Length > MaxHeadingLength || !text.EndsWith(':') || LeadingAmount().IsMatch(text))
        {
            return null;
        }

        var heading = text[..^1].Trim();
        return heading.Length == 0 || heading.Contains(':', StringComparison.Ordinal) || StepNumber().IsMatch(heading) ? null : heading;
    }

    /// <summary>A section's heading line, as <see cref="SectionHeading"/> reads it: "Glaze:".</summary>
    public static string ToHeadingLine(this string section) => $"{section.Trim().TrimEnd(':').Trim()}:";

    /// <summary>
    /// The heading line for a name a site gives a section, reworded when it wouldn't read as a heading as it is: "For
    /// the 3-Ingredient Glaze:", "Sauce - optional:", or a long name cut short. Null when the name says nothing: it is
    /// blank or only numbers a step ("Step 2").
    /// </summary>
    public static string? NameToHeadingLine(this string? name)
    {
        var words = string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim(':', ' ');
        words = InnerColon().Replace(LeadingMarker().Replace(words, string.Empty), " - ");
        if (words.Length == 0 || StepNumber().IsMatch(words))
        {
            return null;
        }

        if (LeadingAmount().IsMatch(words))
        {
            words = $"For the {words}";
        }

        // Room for the colon, and for the ellipsis of a name cut short.
        if (words.Length > MaxHeadingLength - 1)
        {
            var cut = words[..(MaxHeadingLength - 2)];
            var lastSpace = cut.LastIndexOf(' ');
            words = $"{(lastSpace > 0 ? cut[..lastSpace] : cut).TrimEnd(' ', ',', '-')}…";
        }

        var heading = words.ToHeadingLine();
        return heading.SectionHeading() is null ? null : heading;
    }

    /// <summary>Each line that isn't a heading, with the section it is in, or null before the first heading.</summary>
    public static List<(string? Section, string Line)> InSections(this IEnumerable<string> lines)
    {
        var sectioned = new List<(string? Section, string Line)>();
        string? section = null;
        foreach (var line in lines)
        {
            if (line.SectionHeading() is { } heading)
            {
                section = heading;
            }
            else
            {
                sectioned.Add((section, line));
            }
        }

        return sectioned;
    }

    /// <summary>Lines in runs that share a section, in order: [(null, before any heading), ("Glaze", its lines)].</summary>
    public static List<(string? Section, List<string> Lines)> InRuns(this IEnumerable<(string? Section, string Line)> lines)
    {
        var runs = new List<(string? Section, List<string> Lines)>();
        foreach (var (section, line) in lines)
        {
            if (runs.Count == 0 || runs[^1].Section != section)
            {
                runs.Add((section, []));
            }

            runs[^1].Lines.Add(line);
        }

        return runs;
    }

    /// <summary>
    /// The lines without a heading that says nothing: one heading over every line, such as the single "Directions"
    /// section some sites wrap all their steps in. Lines with two sections, or one that starts partway, are kept.
    /// </summary>
    public static List<string> WithoutLoneHeading(this IEnumerable<string> lines)
    {
        var list = lines.Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
        var headings = list.Count(line => line.SectionHeading() is not null);
        return headings == 1 && list.Count > 0 && list[0].SectionHeading() is not null ? list[1..] : list;
    }

    /// <summary>The lines without their headings.</summary>
    public static List<string> WithoutHeadings(this IEnumerable<string> lines) => lines.InSections().Select(item => item.Line).ToList();

    /// <summary>Lines and their sections written out again, each section's heading before its first line.</summary>
    public static List<string> WithHeadings(this IEnumerable<(string? Section, string Line)> lines)
    {
        var written = new List<string>();
        string? section = null;
        foreach (var (lineSection, line) in lines)
        {
            if (!string.IsNullOrWhiteSpace(lineSection) && lineSection != section)
            {
                written.Add(lineSection.ToHeadingLine());
            }

            section = lineSection;
            written.Add(line);
        }

        return written;
    }

    [GeneratedRegex(@"^(?:[▢☐□■•●◦▪*]|-(?!\d))\s*", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingMarker();

    [GeneratedRegex(@"^[\d½⅓⅔¼¾⅕⅖⅗⅘⅙⅚⅛⅜⅝⅞]", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingAmount();

    [GeneratedRegex(@"\s*:\s*", RegexOptions.CultureInvariant)]
    private static partial Regex InnerColon();

    [GeneratedRegex(@"^step\s*\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StepNumber();
}
