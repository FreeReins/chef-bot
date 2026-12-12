using System.Xml.Linq;
using ChefBot.Recipes.Engines.Contracts;

namespace ChefBot.Recipes.Engines.Transformation;

/// <summary>
/// Reads any RSS 2.0, RSS 1.0 (RDF) or Atom feed: its title, and each item's link as a page that may hold a recipe.
/// Only http and https links are kept, made absolute.
/// </summary>
internal sealed class StandardFeed : IRecipeFeedReader
{
    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";
    private static readonly XNamespace Rss1 = "http://purl.org/rss/1.0/";

    public string Name => "Any feed (RSS or Atom)";

    public bool Handles(Uri feed) => true;

    public FeedContents? Read(Uri feed, XDocument document)
    {
        var root = document.Root;
        if (root is null)
        {
            return null;
        }

        return root.Name.LocalName switch
        {
            "rss" => Rss(feed, root),
            "RDF" => Rdf(feed, root),
            "feed" when root.Name.Namespace == Atom => AtomFeed(feed, root),
            _ => null,
        };
    }

    /// <summary>RSS 2.0 (and 0.9x): <c>rss/channel/item/link</c>, or a permalink <c>guid</c> when there is no link.</summary>
    private static FeedContents? Rss(Uri feed, XElement root)
    {
        var channel = root.Element("channel");
        if (channel is null)
        {
            return null;
        }

        var pages = channel.Elements("item")
            .Select(item => Link(feed, item.Element("link")?.Value) ?? Permalink(feed, item.Element("guid")));
        return new FeedContents(Text(channel.Element("title")), Kept(pages));
    }

    /// <summary>RSS 1.0: items sit beside the channel, all in the RSS 1.0 namespace.</summary>
    private static FeedContents Rdf(Uri feed, XElement root)
    {
        var pages = root.Elements(Rss1 + "item").Select(item => Link(feed, item.Element(Rss1 + "link")?.Value));
        return new FeedContents(Text(root.Element(Rss1 + "channel")?.Element(Rss1 + "title")), Kept(pages));
    }

    /// <summary>Atom: each entry's alternate link, the one with no <c>rel</c> or <c>rel="alternate"</c>.</summary>
    private static FeedContents AtomFeed(Uri feed, XElement root)
    {
        var pages = root.Elements(Atom + "entry").Select(entry =>
        {
            var link = entry.Elements(Atom + "link")
                .FirstOrDefault(candidate => (string?)candidate.Attribute("rel") is null or "alternate");
            return Link(feed, (string?)link?.Attribute("href"));
        });
        return new FeedContents(Text(root.Element(Atom + "title")), Kept(pages));
    }

    private static Uri? Permalink(Uri feed, XElement? guid) =>
        guid is not null && (string?)guid.Attribute("isPermaLink") != "false" ? Link(feed, guid.Value) : null;

    /// <summary>A link made absolute against the feed's address; null unless it is an http or https address.</summary>
    private static Uri? Link(Uri feed, string? href)
    {
        if (string.IsNullOrWhiteSpace(href) || !Uri.TryCreate(feed, href.Trim(), out var page))
        {
            return null;
        }

        return page.Scheme == Uri.UriSchemeHttp || page.Scheme == Uri.UriSchemeHttps ? page : null;
    }

    private static List<Uri> Kept(IEnumerable<Uri?> pages) => pages.OfType<Uri>().Distinct().ToList();

    private static string? Text(XElement? element) =>
        string.IsNullOrWhiteSpace(element?.Value) ? null : element.Value.Trim();
}
