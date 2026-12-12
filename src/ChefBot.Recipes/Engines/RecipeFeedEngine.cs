using System.Xml;
using System.Xml.Linq;
using ChefBot.Contracts;
using ChefBot.Recipes.Engines.Contracts;
using ChefBot.Recipes.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Recipes.Engines;

/// <summary>
/// The rules for recipe feeds: which reader reads a feed, which of its pages a check reads, what it forgets, and how
/// its outcome is told. Reads and saves nothing.
/// </summary>
internal sealed class RecipeFeedEngine(IEnumerable<IRecipeFeedReader> readers)
{
    /// <summary>The most new pages one check reads, so a long feed doesn't download a site's whole archive at once.</summary>
    public const int MaxPagesPerCheck = 20;

    /// <summary>How long after a check the next one is due.</summary>
    public TimeSpan CheckEvery { get; } = TimeSpan.FromDays(1);

    /// <summary>The ways of reading feeds, site-specific ones first.</summary>
    public IReadOnlyList<IRecipeFeedReader> Readers { get; } = readers.ToList();

    /// <summary>The reader for a feed: the first registered one that handles its address.</summary>
    /// <exception cref="RuleViolationException">No reader handles it, which only happens if none reads any feed.</exception>
    public IRecipeFeedReader Reader(Uri feed) =>
        Readers.FirstOrDefault(reader => reader.Handles(feed))
            .OrRuleViolation($"ChefBot can't read feeds from {feed.Host}.");

    /// <summary>Reads a downloaded feed with the reader chosen for its address.</summary>
    /// <exception cref="RuleViolationException">The download isn't XML, or isn't a feed the reader understands.</exception>
    public FeedContents Read(IRecipeFeedReader reader, Uri url, WebFeed feed)
    {
        var contents = Parse(feed.Xml) is { } document ? reader.Read(feed.Address, document) : null;
        return contents.OrRuleViolation(
            $"{url} isn't an RSS or Atom feed. Look on the site for a link called RSS or Feed, often at /feed or /rss.xml.");
    }

    /// <summary>
    /// The pages a check reads now: those the feed lists that no feed has linked to before and that aren't in the
    /// library, at most <see cref="MaxPagesPerCheck"/>, in the feed's order. Later is how many more are left for the next check.
    /// </summary>
    public (IReadOnlyList<Uri> Now, int Later) PagesToRead(FeedContents contents, IReadOnlyList<StagedRecipe> known, IReadOnlyList<Recipe> library)
    {
        var fresh = contents.Pages
            .DistinctBy(page => page.ToSourceAddress())
            .Where(page =>
            {
                var address = page.ToSourceAddress();
                return !known.Any(staged => staged.PageUrl.IsSamePageAs(address))
                    && !library.Any(recipe => recipe.SourceUrl.IsSamePageAs(address));
            })
            .ToList();
        return (fresh.Take(MaxPagesPerCheck).ToList(), Math.Max(0, fresh.Count - MaxPagesPerCheck));
    }

    /// <summary>
    /// What a feed staged that it no longer lists and is already dealt with: added or skipped. They can be forgotten,
    /// since an added page is in the library and a skipped one is skipped again. Dismissed pages are kept, so a feed
    /// that lists one again doesn't offer it again, and recipes still waiting are kept until someone decides.
    /// </summary>
    public IReadOnlyList<Guid> Forgotten(Guid feedId, FeedContents contents, IReadOnlyList<StagedRecipe> known) =>
        known
            .Where(staged => staged.FeedId == feedId && staged.Status is StagedRecipeStatus.Added or StagedRecipeStatus.Skipped)
            .Where(staged => !contents.Pages.Any(page => staged.PageUrl.IsSamePageAs(page.ToSourceAddress())))
            .Select(staged => staged.Id)
            .ToList();

    /// <summary>Whether a recipe a feed found is offered: not when the library has a recipe of the same name, archived ones included.</summary>
    public StagedRecipeStatus StatusFor(RecipeText recipe, IReadOnlyList<Recipe> library) =>
        library.Any(existing => existing.Name.Equals(recipe.Name.Trim(), StringComparison.OrdinalIgnoreCase))
            ? StagedRecipeStatus.Skipped
            : StagedRecipeStatus.Waiting;

    /// <summary>What a check found, as shown on the feed.</summary>
    /// <param name="found">Recipes staged.</param>
    /// <param name="skipped">Pages that weren't recipes, or whose recipe the library has by name.</param>
    /// <param name="failed">Pages that couldn't be downloaded, read again next time.</param>
    /// <param name="later">New pages left for the next check.</param>
    public string Outcome(int found, int skipped, int failed, int later)
    {
        var parts = new List<string>
        {
            found switch
            {
                0 => "No new recipes.",
                1 => "Found 1 new recipe.",
                _ => $"Found {found} new recipes.",
            },
        };
        if (skipped > 0)
        {
            parts.Add(skipped == 1
                ? "1 page wasn't a recipe, or is already in your recipes."
                : $"{skipped} pages weren't recipes, or are already in your recipes.");
        }

        if (failed > 0)
        {
            parts.Add(failed == 1
                ? "1 page couldn't be downloaded; the next check tries it again."
                : $"{failed} pages couldn't be downloaded; the next check tries them again.");
        }

        if (later > 0)
        {
            parts.Add(later == 1 ? "1 more page is left for the next check." : $"{later} more pages are left for the next check.");
        }

        return string.Join(" ", parts);
    }

    /// <summary>What a check that couldn't read the feed itself says.</summary>
    public string Failed(string reason) => $"The feed couldn't be read: {reason}";

    /// <summary>The XML, with any DTD ignored and nothing outside it fetched; null when it isn't XML.</summary>
    private static XDocument? Parse(string xml)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml.TrimStart('﻿', ' ', '\t', '\r', '\n')), settings);
            return XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
