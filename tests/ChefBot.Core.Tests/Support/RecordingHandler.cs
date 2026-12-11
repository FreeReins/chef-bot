using System.Net;

namespace ChefBot.Core.Tests.Support;

/// <summary>An HTTP server stand-in: it keeps each request with its body and answers every one with <see cref="Status"/> and <see cref="Reply"/>.</summary>
internal sealed class RecordingHandler : HttpMessageHandler
{
    public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    /// <summary>The body of every answer, when one is needed.</summary>
    public string? Reply { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = string.Empty;
        if (request.Content is not null)
        {
            body = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        Requests.Add((request, body));
        var response = new HttpResponseMessage(Status);
        if (Reply is not null)
        {
            response.Content = new StringContent(Reply);
        }

        return response;
    }
}
