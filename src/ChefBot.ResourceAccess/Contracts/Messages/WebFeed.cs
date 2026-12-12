namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>A downloaded RSS or Atom feed.</summary>
/// <param name="Address">Where the feed was found, after any redirects. Relative links in it are relative to this.</param>
/// <param name="Xml">The feed's XML.</param>
public sealed record WebFeed(Uri Address, string Xml);
