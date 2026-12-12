using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>Downloads recipe pages and feeds from the public web. Addresses on private networks are refused.</summary>
public interface IWebPageAccess
{
    /// <summary>The HTML page at an http or https address, following up to three redirects.</summary>
    /// <exception cref="ChefBot.Contracts.RecipeSourceException">
    /// The address is on a private network, the site couldn't be reached or refused, or the answer isn't a web page
    /// of a sensible size.
    /// </exception>
    Task<WebPage> FetchAsync(Uri address, CancellationToken cancellationToken);

    /// <summary>The RSS or Atom feed at an http or https address, following up to three redirects. Its XML isn't checked.</summary>
    /// <exception cref="ChefBot.Contracts.RecipeSourceException">
    /// The address is on a private network, the site couldn't be reached or refused, or the answer is too large.
    /// </exception>
    Task<WebFeed> FetchFeedAsync(Uri address, CancellationToken cancellationToken);
}
