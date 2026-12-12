namespace ChefBot.Recipes.Engines.Contracts;

/// <summary>What a recipe feed lists.</summary>
/// <param name="Title">The feed's own name for itself, when it gives one.</param>
/// <param name="Pages">The pages its items link to, in the feed's order, usually newest first. Each may or may not hold a recipe.</param>
internal sealed record FeedContents(string? Title, IReadOnlyList<Uri> Pages);
