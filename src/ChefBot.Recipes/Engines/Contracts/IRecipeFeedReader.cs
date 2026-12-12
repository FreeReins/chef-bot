using System.Xml.Linq;

namespace ChefBot.Recipes.Engines.Contracts;

/// <summary>
/// One way of reading recipe feeds. <see cref="Transformation.StandardFeed"/> reads any RSS or Atom feed, taking each
/// item's link as a page that may hold a recipe. When a site's feed needs something different, such as items whose
/// recipe is on another page, add a reader for it in <c>Engines/Transformation/Sites/</c> and register it in
/// <c>RecipesRegistration</c> before <c>StandardFeed</c>; <see cref="RecipeFeedEngine"/> uses the first registered
/// reader that handles a feed's address. Each page is then read by the recipe page reader for its own address
/// (<see cref="IRecipePageReader"/>).
/// </summary>
internal interface IRecipeFeedReader
{
    /// <summary>What the reader is called, such as "Any feed (RSS or Atom)".</summary>
    string Name { get; }

    /// <summary>Whether this reader is the one for the feed's address, usually judged by its host.</summary>
    bool Handles(Uri feed);

    /// <summary>The feed's title and the pages its items link to.</summary>
    /// <param name="feed">Where the feed was found; relative links in it are relative to this.</param>
    /// <param name="document">The feed's XML.</param>
    /// <returns>Null when the XML isn't a feed this reader understands.</returns>
    FeedContents? Read(Uri feed, XDocument document);
}
