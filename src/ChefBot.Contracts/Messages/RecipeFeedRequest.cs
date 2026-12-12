namespace ChefBot.Contracts.Messages;

/// <summary>A recipe feed to read every day.</summary>
/// <param name="Url">The RSS or Atom feed's address, such as https://example.com/feed.</param>
public sealed record RecipeFeedRequest(string? Url);
