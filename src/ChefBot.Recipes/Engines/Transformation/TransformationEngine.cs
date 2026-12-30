using AngleSharp.Html.Parser;
using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Recipes.Engines.Contracts;
using ChefBot.Recipes.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Recipes.Engines.Transformation;

/// <summary>
/// Turns outside data into ChefBot's own: recipe files, recipe web pages and typed-in recipes into stored recipes.
/// It also writes recipes back out: as schema.org files, or as PDF, Markdown or plain text to read.
/// Reads and saves nothing.
/// </summary>
internal sealed class TransformationEngine(
    IngredientCatalog catalog,
    IEnumerable<IRecipeFileFormat> formats,
    IEnumerable<IRecipePageReader> pageReaders)
{
    /// <summary>How many of a recipe page's photo addresses are kept: the cover and the copies to try in its place.</summary>
    public const int MaxPhotoCandidates = 3;

    /// <summary>Every kind of file that can be imported.</summary>
    public IReadOnlyList<IRecipeFileFormat> Formats { get; } = formats.ToList();

    /// <summary>The ways of reading recipe web pages, site-specific ones first.</summary>
    public IReadOnlyList<IRecipePageReader> PageReaders { get; } = pageReaders.ToList();

    /// <summary>The reader for a recipe page: the first registered one that handles its address.</summary>
    /// <exception cref="RuleViolationException">No reader handles it, which only happens if none reads any site.</exception>
    public IRecipePageReader PageReader(Uri url) =>
        PageReaders.FirstOrDefault(reader => reader.Handles(url))
            .OrRuleViolation($"ChefBot can't read recipes from {url.Host}. Type the recipe in instead.");

    /// <summary>
    /// Reads the recipe on a downloaded page with the reader chosen for its address. The recipe's source is the
    /// address that was given, without any <c>#fragment</c>. Only the page's first usable photo is kept, made absolute:
    /// sites list the same photo in several sizes and crops, so one link gives one photo. The next few addresses are
    /// kept as its alternates, to try when the first is too large to keep.
    /// </summary>
    /// <param name="reader">The reader chosen for the address.</param>
    /// <param name="url">The address that was given.</param>
    /// <param name="page">The downloaded page.</param>
    /// <param name="words">The words that sort recipes into courses. The defaults when not given.</param>
    /// <exception cref="RuleViolationException">The reader found no recipe on the page.</exception>
    public RecipeText ReadPage(IRecipePageReader reader, Uri url, WebPage page, ClassifierWords? words = null)
    {
        var document = new HtmlParser().ParseDocument(page.Html);
        var recipe = reader.Read(url, document, words ?? new ClassifierWords())
            .OrRuleViolation(
                "ChefBot couldn't find a recipe on that page. Check the link goes to one recipe, not a list of them, or type the recipe in instead.");

        var images = (recipe.ImageUrls ?? [])
            .Select(image => Uri.TryCreate(page.Address, image, out var absolute) ? absolute : null)
            .Where(image => image is not null && (image.Scheme == Uri.UriSchemeHttp || image.Scheme == Uri.UriSchemeHttps))
            .Select(image => image!.AbsoluteUri)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxPhotoCandidates)
            .ToList();
        return recipe with { SourceUrl = SourceAddress(url), ImageUrls = images.Take(1).ToList(), AlternateImageUrls = images.Skip(1).ToList() };
    }

    /// <summary>A page address as recipes keep it: absolute, without a <c>#fragment</c>.</summary>
    public string SourceAddress(Uri url) => url.ToSourceAddress();

    /// <summary>Reads an uploaded recipe file with the format its name ending belongs to.</summary>
    /// <param name="fileName">The file's name, which decides the format.</param>
    /// <param name="text">The file's text.</param>
    /// <param name="words">The words that sort recipes into courses. The defaults when not given.</param>
    /// <exception cref="RuleViolationException">The file is of a kind ChefBot can't read, or its contents can't be read.</exception>
    public RecipeFile ReadFile(string fileName, string text, ClassifierWords? words = null)
    {
        var extension = Extension(fileName);
        Rule.Require(
            !Formats.OfType<IRecipeArchiveFormat>().Any(f => f.ArchiveExtension == extension),
            $"A {extension} file has to be uploaded as it is, not as text. Import it from the Recipes tab.");

        var candidates = Formats.Where(f => f.Extensions.Contains(extension)).ToList();
        var format = candidates.FirstOrDefault(f => f.CanRead(text)) ?? candidates.LastOrDefault()
            ?? throw CannotImport(extension);

        return format.Read(text, words ?? new ClassifierWords());
    }

    /// <summary>Reads an uploaded archive, such as a Mealie backup .zip, with the format its name ending belongs to.</summary>
    /// <param name="fileName">The archive's name, which decides the format.</param>
    /// <param name="archive">The archive's bytes. It must allow seeking.</param>
    /// <param name="words">The words that sort recipes into courses. The defaults when not given.</param>
    /// <exception cref="RuleViolationException">No format reads archives with that ending, or its contents can't be read.</exception>
    public RecipeFile ReadArchive(string fileName, Stream archive, ClassifierWords? words = null)
    {
        var extension = Extension(fileName);
        var format = Formats.OfType<IRecipeArchiveFormat>().FirstOrDefault(f => f.ArchiveExtension == extension)
            ?? throw CannotImport(extension);

        return format.ReadArchive(archive, words ?? new ClassifierWords());
    }

    /// <summary>The media type of schema.org JSON-LD files.</summary>
    public const string JsonLdType = "application/ld+json";

    /// <summary>The media type of PDF files.</summary>
    public const string PdfType = "application/pdf";

    /// <summary>The media type of Markdown files.</summary>
    public const string MarkdownType = "text/markdown; charset=utf-8";

    /// <summary>The media type of plain text files.</summary>
    public const string TextType = "text/plain; charset=utf-8";

    /// <summary>One recipe as a file of the given format, named after it.</summary>
    public RecipeExportFile ExportFile(Recipe recipe, RecipeExportFormat format)
    {
        var (extension, type) = FileType(format);
        var data = format == RecipeExportFormat.Json ? recipe.ToSchemaJson() : Readable([recipe], format);
        return new RecipeExportFile($"{recipe.Name.ToFileSlug("recipe")}.{extension}", type, data);
    }

    /// <summary>Several recipes, in name order, as one file of the given format named after the day.</summary>
    public RecipeExportFile ExportFile(IEnumerable<Recipe> recipes, DateOnly today, RecipeExportFormat format) =>
        ExportFile(recipes, $"chefbot-recipes-{today:yyyy-MM-dd}", format);

    /// <summary>A cookbook's recipes, in name order, as one file of the given format named after the cookbook.</summary>
    public RecipeExportFile ExportFile(IEnumerable<Recipe> recipes, Cookbook cookbook, RecipeExportFormat format) =>
        ExportFile(recipes, cookbook.Name.ToFileSlug("cookbook"), format);

    private static RecipeExportFile ExportFile(IEnumerable<Recipe> recipes, string fileName, RecipeExportFormat format)
    {
        var (extension, type) = FileType(format);
        var ordered = recipes.OrderBy(recipe => recipe.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var data = format == RecipeExportFormat.Json ? ordered.ToSchemaJson() : Readable(ordered, format);
        return new RecipeExportFile($"{fileName}.{extension}", type, data);
    }

    private static (string Extension, string Type) FileType(RecipeExportFormat format) => format switch
    {
        RecipeExportFormat.Json => ("json", JsonLdType),
        RecipeExportFormat.Pdf => ("pdf", PdfType),
        RecipeExportFormat.Markdown => ("md", MarkdownType),
        RecipeExportFormat.Text => ("txt", TextType),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "There is no such export format."),
    };

    /// <summary>Recipes as a file to read rather than import.</summary>
    private static byte[] Readable(IReadOnlyList<Recipe> recipes, RecipeExportFormat format) => format switch
    {
        RecipeExportFormat.Pdf => recipes.ToPdfFile(),
        RecipeExportFormat.Markdown => recipes.ToMarkdownFile(),
        _ => recipes.ToTextFile(),
    };

    /// <summary>The recipes whose names aren't in the library yet, each name once.</summary>
    public IReadOnlyList<RecipeText> NotYetInLibrary(IEnumerable<RecipeText> recipes, IEnumerable<Recipe> library)
    {
        var taken = library.Select(recipe => recipe.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return recipes.Where(recipe => taken.Add(recipe.Name?.Trim() ?? string.Empty)).ToList();
    }

    /// <summary>
    /// Fills a recipe in from its text. Ingredient rows are left alone when the lines didn't change, and photos are
    /// only touched when the text lists some to download (the recipe form never does).
    /// </summary>
    public void ApplyText(RecipeText text, Recipe recipe, DateTimeOffset now)
    {
        recipe.Name = text.Name.Trim();
        recipe.Course = text.Course;
        recipe.IsSlowCooker = text.IsSlowCooker;
        recipe.Servings = text.Servings ?? recipe.Servings;
        recipe.Description = Tidy(text.Description);
        recipe.Instructions = TidyList(text.Instructions).WithoutLoneHeading();
        recipe.PrepMinutes = text.PrepMinutes;
        recipe.CookMinutes = text.CookMinutes;
        recipe.TotalMinutes = text.TotalMinutes;
        recipe.SourceUrl = Tidy(text.SourceUrl);
        recipe.Author = Tidy(text.Author);
        recipe.YieldText = Tidy(text.YieldText);
        recipe.Notes = Tidy(text.Notes);
        recipe.Tags = Tags(text.Tags);
        recipe.UpdatedAt = now;
        ReplaceIngredients(recipe, FromLines(text.Ingredients ?? []));
        if (text.ImageUrls is not null)
        {
            ReplaceImageSources(recipe, text.ImageUrls);
        }
    }

    /// <summary>
    /// Fills a recipe in again from its page, read again with <see cref="ReadPage"/>, as <see cref="ApplyText"/> does,
    /// without losing what the household gave it. Course and slow cooker stay as they are: the page's are a guess, and
    /// the planner relies on them. Notes are the household's own, so they stay too; the page's notes fill them in only
    /// when the recipe has none. A detail the page doesn't give (description, steps, yield, author, tags) keeps the
    /// recipe's own, and so do the times unless the page gives at least one. Downloaded photos change only when the
    /// recipe has none to show, so a working photo is never dropped for one that might not download. Cookbooks and
    /// uploaded photos always stay.
    /// </summary>
    public void ApplyPageAgain(RecipeText text, Recipe recipe, DateTimeOffset now)
    {
        var pageHasTimes = text.PrepMinutes is not null || text.CookMinutes is not null || text.TotalMinutes is not null;
        var keepsPhoto = recipe.Images.Any(image => image.IsStored);
        ApplyText(
            text with
            {
                Course = recipe.Course,
                IsSlowCooker = recipe.IsSlowCooker,
                Description = Tidy(text.Description) ?? recipe.Description,
                Instructions = TidyList(text.Instructions) is var steps && steps.WithoutHeadings().Count > 0 ? steps : recipe.Instructions,
                PrepMinutes = pageHasTimes ? text.PrepMinutes : recipe.PrepMinutes,
                CookMinutes = pageHasTimes ? text.CookMinutes : recipe.CookMinutes,
                TotalMinutes = pageHasTimes ? text.TotalMinutes : recipe.TotalMinutes,
                Author = Tidy(text.Author) ?? recipe.Author,
                YieldText = Tidy(text.YieldText) ?? recipe.YieldText,
                Notes = Tidy(recipe.Notes) ?? Tidy(text.Notes),
                Tags = Tags(text.Tags) is { Count: > 0 } tags ? tags : recipe.Tags,
                ImageUrls = !keepsPhoto && text.ImageUrls is { Count: > 0 } ? text.ImageUrls : null,
            },
            recipe,
            now);
    }

    /// <summary>
    /// The addresses to try in place of the recipe's cover when it is too large to keep, by the cover's address, for
    /// <see cref="FetchRecipeImages"/>. Empty unless the text's cover is waiting to be downloaded and has alternates.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> PhotoAlternates(RecipeText text, Recipe recipe)
    {
        var cover = text.ImageUrls?.FirstOrDefault()?.Trim();
        var alternates = (text.AlternateImageUrls ?? [])
            .Select(url => url?.Trim() ?? string.Empty)
            .Where(address => address.IsHttpAddress() && address != cover)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (cover is null || alternates.Count == 0 || !recipe.PendingImages().Any(image => image.SourceUrl == cover))
        {
            return new Dictionary<string, IReadOnlyList<string>>();
        }

        return new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [cover] = alternates };
    }

    /// <summary>
    /// Makes the recipe's downloaded photos match the photos on its page, read again with <see cref="ReadPage"/>,
    /// leaving everything else on the recipe as it is. Uploaded photos stay.
    /// </summary>
    public void ReplacePhotoSources(Recipe recipe, RecipeText text, DateTimeOffset now)
    {
        ReplaceImageSources(recipe, text.ImageUrls ?? []);
        recipe.UpdatedAt = now;
    }

    /// <summary>
    /// Builds ingredients from free-text lines such as "1 lb chicken thighs". Blank lines are skipped. A heading line
    /// such as "Glaze:" is not an ingredient: it puts the lines after it, up to the next heading, in that section. One
    /// heading over every line says nothing, so it is left out.
    /// </summary>
    public List<RecipeIngredient> FromLines(IEnumerable<string> lines)
    {
        var ingredients = new List<RecipeIngredient>();
        foreach (var (section, line) in lines.WithoutLoneHeading().InSections())
        {
            var ingredient = FromLine(line);
            ingredient.Section = section;
            ingredients.Add(ingredient);
        }

        return Number(ingredients);
    }

    /// <summary>
    /// Makes the recipe's downloaded photos match the given list. A photo whose address is still listed keeps
    /// its stored bytes, new addresses wait to be downloaded, and ones no longer listed go. Uploaded photos stay.
    /// </summary>
    private static void ReplaceImageSources(Recipe recipe, IEnumerable<string> urls)
    {
        var wanted = urls
            .Select(url => url?.Trim() ?? string.Empty)
            .Where(address => address.IsHttpAddress())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var existing = recipe.Images.Where(image => image.SourceUrl is not null).ToDictionary(image => image.SourceUrl!, StringComparer.Ordinal);
        var uploaded = recipe.Images.Where(image => image.SourceUrl is null);
        var downloaded = wanted.Select(url => existing.GetValueOrDefault(url) ?? new RecipeImage { SourceUrl = url });

        recipe.Images = [.. downloaded, .. uploaded];
        recipe.NumberImages();
    }

    private static string Extension(string? fileName) => Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();

    private RuleViolationException CannotImport(string extension) => new(
        $"ChefBot can't import {(extension.Length > 0 ? $"{extension} files" : "files without a type")} yet. " +
        $"Choose one of these instead: {string.Join(", ", Formats.Select(f => $"{f.Name} ({string.Join(", ", f.Extensions)})"))}.");

    private static string? Tidy(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static List<string> TidyList(IEnumerable<string>? lines) =>
        (lines ?? []).Select(line => line?.Trim() ?? string.Empty).Where(line => line.Length > 0).ToList();

    private static List<string> Tags(IEnumerable<string>? tags) => TidyList(tags).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>
    /// Looks each of a recipe's ingredients up in the catalog again from the line the recipe writes, so a change to
    /// the catalog (shallot no longer filed as onion) reaches recipes saved before it. Lines saved without their text
    /// are left alone. Changes <paramref name="recipe"/> in place; returns true when anything changed.
    /// </summary>
    public bool RefreshIngredientNames(Recipe recipe)
    {
        var changed = false;
        foreach (var ingredient in recipe.Ingredients.Where(ingredient => !string.IsNullOrWhiteSpace(ingredient.Text)))
        {
            var identity = catalog.Identify(ingredient.Text.ParseIngredientLine().Name);
            if (identity.Key != ingredient.Key || identity.CatalogName != ingredient.CatalogName || identity.DisplayName != ingredient.DisplayName)
            {
                (ingredient.Key, ingredient.CatalogName, ingredient.DisplayName) = (identity.Key, identity.CatalogName, identity.DisplayName);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>Swaps in a new ingredient list, leaving the stored rows alone when nothing changed.</summary>
    private static void ReplaceIngredients(Recipe recipe, IReadOnlyList<RecipeIngredient> fresh)
    {
        var current = recipe.Ingredients.OrderBy(i => i.Position).Select(Signature);
        if (current.SequenceEqual(fresh.OrderBy(i => i.Position).Select(Signature)))
        {
            return;
        }

        recipe.Ingredients.Clear();
        recipe.Ingredients.AddRange(fresh);
    }

    private static (string, string?, string, decimal?, string, string, string?, string?) Signature(RecipeIngredient ingredient) =>
        (ingredient.Key, ingredient.CatalogName, ingredient.DisplayName, ingredient.Quantity, ingredient.Unit, ingredient.Text, ingredient.Note,
            ingredient.Section);

    private RecipeIngredient FromLine(string line)
    {
        var parsed = line.ParseIngredientLine();
        var ingredient = Create(parsed.Name, parsed.Quantity, parsed.Unit);
        ingredient.Text = line.Trim();
        return ingredient;
    }

    private RecipeIngredient Create(string name, decimal? quantity, string? unit)
    {
        var identity = catalog.Identify(name);
        return new RecipeIngredient
        {
            Key = identity.Key,
            CatalogName = identity.CatalogName,
            DisplayName = identity.DisplayName,
            Quantity = quantity,
            Unit = unit.NormalizeUnit(),
        };
    }

    private static List<RecipeIngredient> Number(IEnumerable<RecipeIngredient> ingredients)
    {
        var list = ingredients.ToList();
        for (var position = 0; position < list.Count; position++)
        {
            list[position].Position = position;
        }

        return list;
    }
}
