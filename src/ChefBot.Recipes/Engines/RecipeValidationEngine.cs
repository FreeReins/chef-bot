using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Recipes.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Recipes.Engines;

/// <summary>
/// Checks on recipes, their web pages and photos, cookbooks, and AI suggestions for recipes.
/// </summary>
internal sealed class RecipeValidationEngine(IRecipeAccess recipes, ICookbookAccess cookbooks)
{
    /// <summary>The largest photo ChefBot keeps, in bytes.</summary>
    public const int MaxImageBytes = 5 * 1024 * 1024;

    /// <summary>The most photos one recipe can be read from: its pages.</summary>
    public const int MaxRecipePhotos = 4;

    /// <summary>The most photos one recipe can have.</summary>
    public const int MaxImagesPerRecipe = 10;

    /// <summary>A week: no step of cooking a recipe takes longer.</summary>
    private const int MaxMinutes = 7 * 24 * 60;

    /// <summary>The longest name a cookbook can have.</summary>
    public const int MaxCookbookName = 80;

    /// <summary>The longest description a cookbook can have.</summary>
    public const int MaxCookbookDescription = 500;

    /// <summary>The most recipes put in a cookbook at once.</summary>
    private const int MaxCookbookRecipesAtOnce = 500;

    public async Task<Recipe> RecipeAsync(Guid id, CancellationToken cancellationToken) =>
        (await recipes.FindAsync(id, cancellationToken)).OrNotFound($"There is no recipe with id {id}.");

    /// <summary>The recipe, when it can still be planned.</summary>
    /// <exception cref="NotFoundException">It has been archived.</exception>
    public Recipe Active(Recipe recipe)
    {
        Rule.Found(!recipe.IsArchived, "That recipe has been archived, so it is no longer in the library.");
        return recipe;
    }

    public void Recipe(RecipeText recipe)
    {
        Rule.Require(!string.IsNullOrWhiteSpace(recipe.Name), "A recipe needs a name.");

        Rule.Require(recipe.Servings is not (<= 0m), "Servings must be more than zero.");

        Rule.Require(
            (recipe.Ingredients ?? []).Any(line => !string.IsNullOrWhiteSpace(line) && line.SectionHeading() is null),
            "A recipe needs at least one ingredient.");

        foreach (var (minutes, label) in new[] { (recipe.PrepMinutes, "Prep time"), (recipe.CookMinutes, "Cook time"), (recipe.TotalMinutes, "Total time") })
        {
            Rule.Require(minutes is not (< 0 or > MaxMinutes), $"{label} must be between 0 and {MaxMinutes} minutes (a week).");
        }

        Rule.Require(
            string.IsNullOrWhiteSpace(recipe.SourceUrl) || recipe.SourceUrl.Trim().IsHttpAddress(),
            "The source link must be a full web address starting with http:// or https://.");
    }

    /// <summary>
    /// The address of a recipe page to import. An address typed without <c>https://</c>, such as
    /// <c>example.com/soup</c>, gets it added.
    /// </summary>
    public Uri RecipePageAddress(string? url)
    {
        var trimmed = url?.Trim() ?? string.Empty;
        if (trimmed.Length > 0 && !trimmed.Contains("://", StringComparison.Ordinal))
        {
            trimmed = "https://" + trimmed;
        }

        var address = trimmed.IsHttpAddress() && Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) && parsed.Host.Contains('.')
            ? parsed
            : null;
        return address.OrRuleViolation("Enter the full address of a recipe page, such as https://example.com/recipes/soup.");
    }

    /// <summary>Refuses a page the library already has a recipe from, archived ones included, before it is downloaded.</summary>
    public void PageNotInLibrary(string sourceUrl, IEnumerable<Recipe> library)
    {
        var same = library.FirstOrDefault(existing => existing.SourceUrl.IsSamePageAs(sourceUrl));
        Rule.NoConflict(same is not null, $"That page is already in your recipes{Archived(same)} as {same?.Name}, so nothing was added.");
    }

    /// <summary>The web page a recipe came from, to import it again.</summary>
    /// <exception cref="RuleViolationException">The recipe has no web address.</exception>
    public Uri PageToReimport(Recipe recipe)
    {
        Rule.Require(
            recipe.SourceUrl.IsHttpAddress(),
            $"{recipe.Name} has no web page to import it again from. Add the page's address in the recipe form, then try again.");
        return RecipePageAddress(recipe.SourceUrl);
    }

    /// <summary>
    /// Refuses the name a recipe's page gives it now when another recipe in the library, archived ones included, has it.
    /// </summary>
    public void NameFreeFor(Recipe recipe, RecipeText text, IEnumerable<Recipe> library)
    {
        var name = text.Name.Trim();
        var same = library.FirstOrDefault(existing => existing.Id != recipe.Id && existing.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        Rule.NoConflict(
            same is not null,
            $"The page now calls this recipe {name}, which another of your recipes is called{Archived(same)}, so nothing changed. Rename that one, then import this again.");
    }

    /// <summary>
    /// Refuses the address a recipe's page gives it now when another recipe in the library, archived ones included,
    /// came from that page, so two recipes never share one.
    /// </summary>
    public void PageFreeFor(Recipe recipe, RecipeText text, IEnumerable<Recipe> library)
    {
        var same = library.FirstOrDefault(existing => existing.Id != recipe.Id && existing.SourceUrl.IsSamePageAs(text.SourceUrl));
        Rule.NoConflict(
            same is not null,
            $"That page is already in your recipes{Archived(same)} as {same?.Name}, so nothing changed. Change the source link of that one, then import this again.");
    }

    /// <summary>The address of a recipe feed, with https:// added when it has no scheme.</summary>
    /// <exception cref="RuleViolationException">It isn't a web address.</exception>
    public Uri FeedAddress(string? url)
    {
        var trimmed = url?.Trim() ?? string.Empty;
        if (trimmed.Length > 0 && !trimmed.Contains("://", StringComparison.Ordinal))
        {
            trimmed = "https://" + trimmed;
        }

        var address = trimmed.IsHttpAddress() && Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) && parsed.Host.Contains('.')
            ? parsed
            : null;
        return address.OrRuleViolation("Enter the full address of an RSS or Atom feed, such as https://example.com/feed.");
    }

    /// <summary>Refuses a feed that is already added.</summary>
    public void FeedNotAdded(Uri url, IEnumerable<RecipeFeed> feeds)
    {
        var same = feeds.FirstOrDefault(feed => feed.Url.IsSamePageAs(url.AbsoluteUri));
        Rule.NoConflict(same is not null, $"That feed is already added, as {same?.Title ?? same?.Url}.");
    }

    /// <summary>A staged recipe still waiting to be added or dismissed, with the recipe a feed found.</summary>
    /// <exception cref="NotFoundException">There is no such staged recipe, or it was already added or dismissed.</exception>
    public (StagedRecipe Staged, RecipeText Recipe) Waiting(StagedRecipe? staged)
    {
        var found = staged.OrNotFound("That recipe from your feeds is gone. It may have been removed with its feed.");
        Rule.Found(
            found.Status == StagedRecipeStatus.Waiting,
            "That recipe from your feeds was already added or dismissed. Refresh to see what is waiting.");
        return (found, found.Recipe.OrNotFound("That recipe from your feeds has nothing to add. Dismiss it instead."));
    }

    /// <summary>Refuses a recipe whose name the library already has, archived ones included, as file imports do.</summary>
    public void NameNotInLibrary(RecipeText recipe, IEnumerable<Recipe> library)
    {
        var same = library.FirstOrDefault(existing => existing.Name.Equals(recipe.Name.Trim(), StringComparison.OrdinalIgnoreCase));
        Rule.NoConflict(
            same is not null,
            $"{same?.Name} is already in your recipes{Archived(same)}, so nothing was added. Rename that one to import this.");
    }

    /// <summary>Checks a photo's bytes and says what kind of image it is, judged from the bytes, not the file name.</summary>
    /// <returns>The image's media type, such as image/jpeg.</returns>
    public string Image(byte[]? data)
    {
        Rule.Require(data is { Length: > 0 }, "That image is empty. Choose a photo file and try again.");

        Rule.Require(data.Length <= MaxImageBytes, $"That image is larger than {MaxImageBytes / 1024 / 1024} MB. Choose a smaller one.");

        return data.ImageMediaType()
            .OrRuleViolation("That file isn't a photo ChefBot can show. Choose a JPEG, PNG, WebP or GIF image.");
    }

    /// <summary>True when a photo's bytes are more than <see cref="MaxImageBytes"/>, too large to keep.</summary>
    public bool ImageTooLarge(byte[] data) => data.Length > MaxImageBytes;

    /// <summary>Checks photos of a recipe to read: one to <see cref="MaxRecipePhotos"/> images ChefBot can show.</summary>
    /// <returns>The photos with their media types, in order.</returns>
    public IReadOnlyList<AiImage> RecipePhotos(IReadOnlyList<byte[]>? photos)
    {
        Rule.Require(photos is { Count: > 0 }, "Choose a photo of the recipe first.");

        Rule.Require(photos.Count <= MaxRecipePhotos, $"Choose up to {MaxRecipePhotos} photos: the pages of one recipe.");

        return photos.Select(photo => new AiImage(photo, Image(photo))).ToList();
    }

    /// <summary>The tag asked for, trimmed.</summary>
    /// <exception cref="RuleViolationException">No tag was given.</exception>
    public string Tag(string? tag)
    {
        Rule.Require(!string.IsNullOrWhiteSpace(tag), "Say which tag to take off the recipe, such as ?tag=veggie.");
        return tag!.Trim();
    }

    /// <summary>Checks the recipe has room for one more photo.</summary>
    public void RoomForImage(Recipe recipe)
    {
        Rule.Require(
            recipe.Images.Count < MaxImagesPerRecipe,
            $"A recipe can have up to {MaxImagesPerRecipe} photos. Remove one before adding another.");
    }

    /// <summary>The recipe's photo with that id.</summary>
    public RecipeImage ImageOn(Recipe recipe, Guid imageId) =>
        recipe.Images.FirstOrDefault(image => image.Id == imageId)
            .OrNotFound($"{recipe.Name} has no photo with id {imageId}.");

    private static string Archived(Recipe? recipe) => recipe is { IsArchived: true } ? " (archived)" : string.Empty;

    /// <summary>A cookbook that exists.</summary>
    /// <exception cref="NotFoundException">There is no such cookbook.</exception>
    public async Task<Cookbook> CookbookAsync(Guid id, CancellationToken cancellationToken) =>
        (await cookbooks.FindAsync(id, cancellationToken))
            .OrNotFound("That cookbook no longer exists. Reload the page and choose another.");

    /// <summary>The id of the cookbook with this name, in any case; null when no name is given.</summary>
    /// <exception cref="NotFoundException">There is no cookbook with that name.</exception>
    public async Task<Guid?> CookbookNamedAsync(string? name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var all = await cookbooks.ListAsync(cancellationToken);
        var id = all.FirstOrDefault(cookbook => string.Equals(cookbook.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;
        return id.OrNotFound(all.Count == 0
            ? $"There is no cookbook called {name.Trim()}; the household has no cookbooks. Leave the cookbook out."
            : $"There is no cookbook called {name.Trim()}. The cookbooks are: {string.Join(", ", all.Select(cookbook => cookbook.Name))}.");
    }

    /// <summary>
    /// Checks a cookbook's name and description, and returns them tidied: the name has words and no other cookbook
    /// has it in any case; an empty description becomes null.
    /// </summary>
    /// <param name="draft">The name and description given.</param>
    /// <param name="renaming">The cookbook being renamed, which may keep its own name; null for a new one.</param>
    /// <param name="cancellationToken">Stops the check.</param>
    public async Task<(string Name, string? Description)> CookbookDraftAsync(CookbookDraft? draft, Guid? renaming, CancellationToken cancellationToken)
    {
        var name = string.Join(' ', (draft?.Name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Rule.Require(name.Length != 0, "Give the cookbook a name.");

        Rule.Require(name.Length <= MaxCookbookName, $"Keep cookbook names to {MaxCookbookName} characters or fewer.");

        var description = draft?.Description?.Trim();
        Rule.Require(
            description is not { Length: > MaxCookbookDescription },
            $"Keep the cookbook's description to {MaxCookbookDescription} characters or fewer.");

        var taken = (await cookbooks.ListAsync(cancellationToken))
            .FirstOrDefault(other => other.Id != renaming && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase));
        Rule.Require(taken is null, $"There's already a cookbook called {taken?.Name}. Pick another name.");

        return (name, string.IsNullOrEmpty(description) ? null : description);
    }

    /// <summary>The cookbooks a recipe is put in, each once.</summary>
    /// <exception cref="NotFoundException">One of them doesn't exist.</exception>
    public async Task<List<Guid>> CookbookIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        var known = (await cookbooks.ListAsync(cancellationToken)).Select(cookbook => cookbook.Id).ToHashSet();
        var wanted = ids.Distinct().ToList();
        Rule.Found(wanted.All(known.Contains), "One of those cookbooks no longer exists. Reload the page and choose again.");
        return wanted;
    }

    /// <summary>The recipes to put in a cookbook: each one once, and each one that can be planned.</summary>
    public async Task<List<Recipe>> RecipesForCookbookAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken)
    {
        var wanted = (ids ?? []).Distinct().ToList();
        Rule.Require(wanted.Count != 0, "Choose at least one recipe to add to the cookbook.");

        Rule.Require(wanted.Count <= MaxCookbookRecipesAtOnce, $"Add up to {MaxCookbookRecipesAtOnce} recipes at a time.");

        var found = new List<Recipe>();
        foreach (var id in wanted)
        {
            var recipe = await recipes.FindAsync(id, cancellationToken);
            Rule.Found(
                recipe is not null && !recipe.IsArchived,
                "One of those recipes is no longer in the library. Reload the page and choose again.");

            found.Add(recipe);
        }

        return found;
    }

    /// <summary>The recipe's suggestion, when there is one.</summary>
    /// <exception cref="NotFoundException">The recipe has no suggestions.</exception>
    public RecipeSuggestion Suggestion(RecipeSuggestion? suggestion) =>
        suggestion.OrNotFound("This recipe has no suggestions. Ask for some with Improve with AI.");

    /// <summary>The changes to make: suggestions still waiting, for the recipe as it is now, with at least one chosen.</summary>
    /// <param name="suggestion">The recipe's suggestion.</param>
    /// <param name="fingerprint">The recipe's fingerprint now.</param>
    /// <param name="changeIds">The changes chosen.</param>
    /// <exception cref="NotFoundException">The suggestions were already applied or dismissed.</exception>
    /// <exception cref="ConflictException">The recipe changed after the suggestions were made.</exception>
    /// <exception cref="RuleViolationException">None of the chosen changes is one of the suggestions.</exception>
    public IReadOnlyList<SuggestedChange> ChangesToApply(RecipeSuggestion suggestion, string fingerprint, IReadOnlyList<int>? changeIds)
    {
        Rule.Found(
            suggestion.Status == RecipeSuggestionStatus.Waiting,
            "These suggestions were already applied or dismissed. Ask for new ones with Improve with AI.");

        Rule.NoConflict(
            suggestion.BasedOn != fingerprint,
            "This recipe changed after the suggestions were made. Ask for new ones with Improve with AI.");

        var wanted = (changeIds ?? []).ToHashSet();
        var chosen = suggestion.Changes.Where(change => wanted.Contains(change.Id)).ToList();
        Rule.Require(chosen.Count > 0, "Tick at least one suggestion to apply, or dismiss them.");
        return chosen;
    }
}
