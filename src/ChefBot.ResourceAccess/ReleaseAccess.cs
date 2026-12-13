using System.Net;
using System.Reflection;
using System.Text.Json;
using ChefBot.Contracts;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IReleaseAccess"/>
/// <remarks>Asks GitHub's REST API, without signing in, which allows 60 requests an hour from one address.</remarks>
internal sealed class ReleaseAccess(HttpClient http) : IReleaseAccess
{
    /// <summary>The repository ChefBot is released from. The Windows updater (deploy/windows/update.ps1) names it too.</summary>
    public const string Repository = "FreeReins/chef-bot";

    private static readonly Uri LatestAddress = new($"https://api.github.com/repos/{Repository}/releases/latest");

    public string RunningVersion { get; } = ReadRunningVersion();

    public async Task<Release?> GetLatestAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestAddress);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null; // nothing released yet
            }

            if (IsRateLimited(response))
            {
                throw new UpdateException("GitHub is limiting how often this address can ask. Try again in an hour.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new UpdateException(
                    $"GitHub answered with HTTP {(int)response.StatusCode}. Try again later; if it keeps happening, check a proxy or firewall isn't blocking api.github.com.");
            }

            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
            return Read(json.RootElement);
        }
        catch (HttpRequestException exception)
        {
            throw new UpdateException("ChefBot couldn't reach GitHub. Check ChefBot can reach the internet, and that a firewall isn't blocking api.github.com.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UpdateException("GitHub took too long to answer. Try again later.", exception);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new UpdateException("GitHub's answer didn't describe a release. Try again later.", exception);
        }
    }

    /// <summary>
    /// GitHub says it is limiting requests with HTTP 429, or with 403 and no requests left (x-ratelimit-remaining: 0)
    /// or a Retry-After. Any other 403 is a refusal, often from a proxy.
    /// </summary>
    private static bool IsRateLimited(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.TooManyRequests
        || (response.StatusCode == HttpStatusCode.Forbidden
            && (response.Headers.RetryAfter is not null
                || (response.Headers.TryGetValues("x-ratelimit-remaining", out var remaining) && remaining.Contains("0"))));

    private static Release Read(JsonElement release)
    {
        var tag = release.GetProperty("tag_name").GetString() ?? throw new FormatException("The release has no tag.");
        var page = release.GetProperty("html_url").GetString() ?? throw new FormatException("The release has no page.");
        return new Release(tag.TrimStart('v', 'V'), new Uri(page), release.GetProperty("published_at").GetDateTimeOffset());
    }

    /// <summary>The entry assembly's informational version (set from <c>-p:Version</c>), without the "+commit" the SDK adds.</summary>
    private static string ReadRunningVersion()
    {
        var version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return string.IsNullOrWhiteSpace(version) ? "0.0.0-dev" : version.Split('+')[0];
    }
}
