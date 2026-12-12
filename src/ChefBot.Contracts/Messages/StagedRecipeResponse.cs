namespace ChefBot.Contracts.Messages;

/// <summary>A recipe a feed found, waiting for someone to add it to the library or dismiss it.</summary>
/// <param name="Id">The staged recipe's id; not a recipe's id until it is added.</param>
/// <param name="FeedId">The feed that found it.</param>
/// <param name="FeedName">The feed's name, or its address when it has none.</param>
/// <param name="Name">The recipe's name.</param>
/// <param name="Course">The kind of dish it is.</param>
/// <param name="Description">A short summary of the dish.</param>
/// <param name="SourceUrl">The page it was read from.</param>
/// <param name="TotalMinutes">The whole time in minutes, when the page gives it.</param>
/// <param name="Servings">How many servings it makes, when known.</param>
/// <param name="Ingredients">Its ingredient lines, as the page wrote them.</param>
/// <param name="FoundAt">When the feed check found it.</param>
public sealed record StagedRecipeResponse(
    Guid Id,
    Guid FeedId,
    string FeedName,
    string Name,
    RecipeCourse Course,
    string? Description,
    string SourceUrl,
    int? TotalMinutes,
    decimal? Servings,
    IReadOnlyList<string> Ingredients,
    DateTimeOffset FoundAt);
