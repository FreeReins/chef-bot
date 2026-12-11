using ChefBot.Contracts;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IImageSourceAccess"/>
/// <remarks>Its <see cref="HttpClient"/> uses <see cref="PublicWebExtensions.OnlyToPublicWeb"/>, set up in <c>CoreRegistration</c>.</remarks>
internal sealed class ImageSourceAccess(HttpClient http) : IImageSourceAccess
{
    public async Task<byte[]> DownloadAsync(string url, int maxBytes, CancellationToken cancellationToken)
    {
        if (!url.IsHttpAddress())
        {
            throw new RecipeSourceException($"The photo address {url} isn't a web address.");
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new RecipeSourceException($"The photo at {url} couldn't be downloaded: HTTP {(int)response.StatusCode}.");
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var copy = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while (copy.Length <= maxBytes && (read = await body.ReadAsync(buffer, cancellationToken)) > 0)
            {
                copy.Write(buffer, 0, read);
            }

            return copy.ToArray();
        }
        catch (HttpRequestException exception) when (exception.PublicWebRefusal() is { } refusal)
        {
            throw refusal;
        }
        catch (HttpRequestException exception)
        {
            throw new RecipeSourceException($"The photo at {url} couldn't be downloaded: {exception.Message}", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RecipeSourceException($"The photo at {url} took too long to download.", exception);
        }
    }
}
