namespace ChefBot.Contracts.Messages;

/// <summary>The recipes whose web pages ChefBot will read again for a photo, in the background.</summary>
/// <param name="Queued">How many recipes' pages will be read.</param>
public sealed record PhotoFetchResponse(int Queued);
