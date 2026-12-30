using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChefBot.Contracts;
using ChefBot.Recipes.Extensions;
using ChefBot.Utilities;

namespace ChefBot.Recipes.Engines.Transformation;

/// <summary>Reading the values the JSON-based recipe file formats hold.</summary>
internal static partial class JsonElementExtensions
{
    /// <summary>The heading of a section whose page gives it no name, when it follows one that has a name.</summary>
    private const string UnnamedSection = "Next steps:";

    /// <exception cref="RuleViolationException">The text isn't JSON.</exception>
    public static JsonDocument ParseJsonFile(this string text, string kind)
    {
        try
        {
            return JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException)
        {
            throw Rule.Violation($"That file isn't a {kind} file. Export your recipes as JSON and try again.");
        }
    }

    /// <summary>A property by name, ignoring case, so "Name" and "name" both work.</summary>
    public static JsonElement? Property(this JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object) return null;
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return property.Value;
        }

        return null;
    }

    public static string? Text(this JsonElement? value) => value?.Text();

    public static string? Text(this JsonElement value) => value is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

    /// <summary>The objects in an array property, or nothing when it is missing.</summary>
    public static IEnumerable<JsonElement> Rows(this JsonElement element, string name)
    {
        if (element.Property(name) is not { ValueKind: JsonValueKind.Array } list)
        {
            return [];
        }

        return list.EnumerateArray().Where(row => row.ValueKind == JsonValueKind.Object);
    }

    /// <summary>A number, or the first number in text such as "4 servings". Null when there is none or it isn't positive.</summary>
    public static decimal? PositiveAmount(this JsonElement? value)
    {
        decimal? found = value switch
        {
            { ValueKind: JsonValueKind.Number } number when number.TryGetDecimal(out var amount) => amount,
            { ValueKind: JsonValueKind.Array } list => list.EnumerateArray().Select(item => ((JsonElement?)item).PositiveAmount()).FirstOrDefault(amount => amount is not null),
            { ValueKind: JsonValueKind.String } words when FirstNumber().Match(words.GetString() ?? string.Empty) is { Success: true } match =>
                decimal.Parse(match.Value, CultureInfo.InvariantCulture),
            _ => null,
        };
        return found is > 0m ? found : null;
    }

    /// <summary>A cooking time in minutes: a number of minutes, or text that <see cref="DurationExtensions.ParseMinutes"/> reads.</summary>
    public static int? Minutes(this JsonElement? value) => value switch
    {
        { ValueKind: JsonValueKind.Number } number when number.TryGetDouble(out var minutes) => minutes.ToString(CultureInfo.InvariantCulture).ParseMinutes(),
        { ValueKind: JsonValueKind.String } text => text.GetString().ParseMinutes(),
        _ => null,
    };

    /// <summary>
    /// Lines of text from a string (one per line, with wrapped lines joined: see
    /// <see cref="StepTextExtensions.StepLines"/>), an array, or objects carrying <c>text</c> or <c>name</c>. Nested
    /// lists (<c>itemListElement</c>) are flattened, each schema.org HowToSection's name first as a heading line
    /// ("Glaze:"). Blank lines are dropped.
    /// </summary>
    public static List<string> TextList(this JsonElement? value) => Lines(value).Select(line => line.Trim()).Where(line => line.Length > 0).ToList();

    /// <summary>Image addresses from a string, an array, or ImageObjects with a <c>url</c> or <c>contentUrl</c>.</summary>
    public static List<string> ImageUrls(this JsonElement? value) => value switch
    {
        { ValueKind: JsonValueKind.String } text => [.. new[] { text.GetString()?.Trim() }.OfType<string>().Where(url => url.Length > 0)],
        { ValueKind: JsonValueKind.Array } list => list.EnumerateArray().SelectMany(item => ((JsonElement?)item).ImageUrls()).Distinct(StringComparer.Ordinal).ToList(),
        { ValueKind: JsonValueKind.Object } image => (image.Property("url") ?? image.Property("contentUrl")).ImageUrls(),
        _ => [],
    };

    /// <summary>A name from a string, an object with a <c>name</c>, or a list of them joined with commas.</summary>
    public static string? NameList(this JsonElement? value)
    {
        IEnumerable<string> Each(JsonElement? item) => item switch
        {
            { ValueKind: JsonValueKind.String } text => [text.GetString() ?? string.Empty],
            { ValueKind: JsonValueKind.Array } list => list.EnumerateArray().SelectMany(entry => Each(entry)),
            { ValueKind: JsonValueKind.Object } named => Each(named.Property("name")),
            _ => [],
        };

        var names = Each(value).Select(name => name.Trim()).Where(name => name.Length > 0).ToList();
        return names.Count > 0 ? string.Join(", ", names) : null;
    }

    /// <summary>
    /// A yield's wording when it says more than the servings do: "one 9-inch pie" or "24 cookies", but not "4" or
    /// "4 servings".
    /// </summary>
    public static string? YieldWords(this string? text) =>
        text.Tidy() is { } tidy && !OnlyServings().IsMatch(tidy) ? tidy : null;

    /// <summary>Text that isn't blank, trimmed, or null.</summary>
    public static string? Tidy(this string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static IEnumerable<string> Lines(JsonElement? value) => value switch
    {
        { ValueKind: JsonValueKind.String } text => (text.GetString() ?? string.Empty).StepLines(),
        { ValueKind: JsonValueKind.Array } list => ListLines(list),
        { ValueKind: JsonValueKind.Object } item when item.Property("itemListElement") is { } inner => Lines(inner),
        { ValueKind: JsonValueKind.Object } item => Lines(item.Property("text") ?? item.Property("name")),
        _ => [],
    };

    /// <summary>
    /// A list's lines, each HowToSection's heading before its own. A section without a name that says anything, after
    /// one that has, starts with <see cref="UnnamedSection"/>, so its lines don't join the section before it. A section
    /// without lines gets no heading.
    /// </summary>
    private static List<string> ListLines(JsonElement list)
    {
        var lines = new List<string>();
        var named = false;
        foreach (var item in list.EnumerateArray())
        {
            var inner = Lines(item).Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
            if (inner.Count > 0 && IsSection(item))
            {
                var heading = item.Property("name").Text().NameToHeadingLine();
                if (heading is not null || named)
                {
                    lines.Add(heading ?? UnnamedSection);
                }

                named = heading is not null;
            }

            lines.AddRange(inner);
        }

        return lines;
    }

    /// <summary>Whether this is a schema.org HowToSection. A HowToStep can hold a list too, but heads no section.</summary>
    private static bool IsSection(JsonElement item) => item.Property("@type") switch
    {
        { ValueKind: JsonValueKind.String } type => IsSectionType(type),
        { ValueKind: JsonValueKind.Array } types => types.EnumerateArray().Any(IsSectionType),
        _ => false,
    };

    private static bool IsSectionType(JsonElement type) =>
        type.Text()?.Split('/', ':')[^1].Equals("HowToSection", StringComparison.OrdinalIgnoreCase) == true;

    [GeneratedRegex(@"^\d+(\.\d+)?\s*(servings?|portions?|people|persons?|serves)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnlyServings();

    [GeneratedRegex(@"\d+(\.\d+)?")]
    private static partial Regex FirstNumber();
}
