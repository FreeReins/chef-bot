using ChefBot.Contracts;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Fakes;

/// <summary>The web, as far as recipe pages and feeds go: addresses it knows give their text, any other fails.</summary>
internal sealed class FakeWebPages : IWebPageAccess
{
    public Dictionary<string, string> Pages { get; } = [];

    public List<Uri> Requested { get; } = [];

    /// <summary>Pages whose download fails in a way nobody expected, as a bug would.</summary>
    public Dictionary<string, Exception> Faults { get; } = [];

    public Task<WebPage> FetchAsync(Uri address, CancellationToken cancellationToken)
    {
        Requested.Add(address);
        if (Faults.TryGetValue(address.AbsoluteUri, out var fault))
        {
            throw fault;
        }

        return Pages.TryGetValue(address.AbsoluteUri, out var html)
            ? Task.FromResult(new WebPage(address, html))
            : throw new RecipeSourceException($"Nothing at {address}.");
    }

    public Task<WebFeed> FetchFeedAsync(Uri address, CancellationToken cancellationToken)
    {
        Requested.Add(address);
        return Pages.TryGetValue(address.AbsoluteUri, out var xml)
            ? Task.FromResult(new WebFeed(address, xml))
            : throw new RecipeSourceException($"Nothing at {address}.");
    }
}
