using ChefBot.Contracts;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Fakes;

/// <summary>The web, as far as photos go: addresses it knows give their bytes, any other fails.</summary>
internal sealed class FakeImageSource : IImageSourceAccess
{
    public Dictionary<string, byte[]> Files { get; } = [];

    public List<string> Requested { get; } = [];

    public Task<byte[]> DownloadAsync(string url, int maxBytes, CancellationToken cancellationToken)
    {
        Requested.Add(url);
        if (!Files.TryGetValue(url, out var data))
        {
            throw new RecipeSourceException($"Nothing at {url}.");
        }

        return Task.FromResult(data.Take(maxBytes + 1).ToArray());
    }
}
