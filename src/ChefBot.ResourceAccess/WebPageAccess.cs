using System.Text;
using ChefBot.Contracts;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IWebPageAccess"/>
/// <remarks>Its <see cref="HttpClient"/> uses <see cref="PublicWebExtensions.OnlyToPublicWeb"/>, set up in <c>CoreRegistration</c>.</remarks>
internal sealed class WebPageAccess(HttpClient http) : IWebPageAccess
{
    /// <summary>Recipe pages and feeds are rarely over 1 MB; anything much larger isn't one.</summary>
    private const int MaxBytes = 5 * 1024 * 1024;

    private static readonly string[] HtmlTypes = ["text/html", "application/xhtml+xml"];

    public async Task<WebPage> FetchAsync(Uri address, CancellationToken cancellationToken)
    {
        var (found, text) = await DownloadAsync(
            address,
            "text/html,application/xhtml+xml;q=0.9,*/*;q=0.5",
            mediaType => HtmlTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase)
                ? null
                : $"That link is a {mediaType} file, not a web page. Use the link to the recipe's page.",
            "That page is larger than 5 MB, which is more than any recipe page needs. Check the link.",
            cancellationToken);
        return new WebPage(found, text);
    }

    public async Task<WebFeed> FetchFeedAsync(Uri address, CancellationToken cancellationToken)
    {
        // Feeds are served under many types, text/plain and text/html among them, so the XML itself decides.
        var (found, text) = await DownloadAsync(
            address,
            "application/rss+xml,application/atom+xml,application/rdf+xml;q=0.9,application/xml;q=0.8,text/xml;q=0.8,*/*;q=0.5",
            _ => null,
            "That feed is larger than 5 MB, which is more than any feed needs. Check the address.",
            cancellationToken);
        return new WebFeed(found, text);
    }

    /// <summary>Downloads the text at an address, following redirects, and says where it was found.</summary>
    /// <param name="address">The address to download.</param>
    /// <param name="accept">The Accept header: what kinds of file are wanted.</param>
    /// <param name="refuseType">Given the answer's media type, why it isn't wanted; null to take it.</param>
    /// <param name="tooLarge">What to say when the answer is over <see cref="MaxBytes"/>.</param>
    /// <param name="cancellationToken">Stops the download.</param>
    private async Task<(Uri Address, string Text)> DownloadAsync(
        Uri address, string accept, Func<string, string?> refuseType, string tooLarge, CancellationToken cancellationToken)
    {
        var site = address.Host;
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd(accept);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new RecipeSourceException(
                    $"{site} answered with HTTP {(int)response.StatusCode}, so ChefBot couldn't read the page. " +
                    "Check the link works in your browser; if it does, the site may not let ChefBot in, so type the recipe in instead.");
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (mediaType is not null && refuseType(mediaType) is { } refusal)
            {
                throw new RecipeSourceException(refusal);
            }

            var bytes = await ReadUpToAsync(response.Content, tooLarge, cancellationToken);
            var text = TextEncoding(response.Content.Headers.ContentType?.CharSet).GetString(bytes);
            return (response.RequestMessage?.RequestUri ?? address, text);
        }
        catch (HttpRequestException exception) when (exception.PublicWebRefusal() is { } refusal)
        {
            throw refusal;
        }
        catch (HttpRequestException exception)
        {
            throw new RecipeSourceException($"ChefBot couldn't reach {site}: {exception.Message} Check the link and try again.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RecipeSourceException($"{site} took too long to answer. Try again later, or type the recipe in instead.", exception);
        }
    }

    private static async Task<byte[]> ReadUpToAsync(HttpContent content, string tooLarge, CancellationToken cancellationToken)
    {
        await using var body = await content.ReadAsStreamAsync(cancellationToken);
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            copy.Write(buffer, 0, read);
            if (copy.Length > MaxBytes)
            {
                throw new RecipeSourceException(tooLarge);
            }
        }

        return copy.ToArray();
    }

    /// <summary>The text encoding the server named, or UTF-8 when it named none ChefBot knows.</summary>
    private static Encoding TextEncoding(string? charset)
    {
        try
        {
            return string.IsNullOrWhiteSpace(charset) ? Encoding.UTF8 : Encoding.GetEncoding(charset.Trim('"', ' '));
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8;
        }
    }
}
