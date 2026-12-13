namespace ChefBot.Recipes.Engines.Contracts;

/// <summary>What one check of a recipe feed found among the new pages it read.</summary>
/// <param name="Found">Recipes staged for review.</param>
/// <param name="NotRecipes">Pages with no recipe on them, such as articles and round-ups.</param>
/// <param name="InLibrary">Recipes passed over because the library has one of the same name.</param>
/// <param name="Unreadable">Pages the page reader failed on.</param>
/// <param name="Failed">Pages that couldn't be downloaded, read again next time.</param>
/// <param name="Later">New pages left for the next check.</param>
/// <param name="FirstProblem">The first page the reader failed on and why, to show beside <paramref name="Unreadable"/>.</param>
internal sealed record FeedCheckTally(
    int Found = 0, int NotRecipes = 0, int InLibrary = 0, int Unreadable = 0, int Failed = 0, int Later = 0, string? FirstProblem = null);
