using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// The household's food journal: favourite recipes, reviews and ratings, the food history and the kitchen achievements.
/// </summary>
public interface IJournalManager
{
    /// <summary>Marks a recipe as one of a person's favourites. Marking it again changes nothing.</summary>
    /// <returns>The recipe, with everyone who now has it as a favourite.</returns>
    /// <exception cref="NotFoundException">There is no such recipe or person, or the recipe has been archived.</exception>
    Task<RecipeSummaryResponse> AddFavouriteAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    /// <summary>Takes a recipe off a person's favourites. Taking off one that isn't there changes nothing.</summary>
    /// <returns>The recipe, with everyone who still has it as a favourite.</returns>
    /// <exception cref="NotFoundException">There is no such recipe, or it has been archived.</exception>
    Task<RecipeSummaryResponse> RemoveFavouriteAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// The household's kitchen achievements: the first steps, badges with bronze, silver and gold tiers, and the
    /// points and chef rank they add up to, with what <paramref name="userId"/> hasn't been shown yet.
    /// </summary>
    Task<AchievementsResponse> GetAchievementsAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Remembers that <paramref name="userId"/> was shown the new achievements up to one of them.</summary>
    Task MarkAchievementsSeenAsync(Guid userId, AchievementsSeenRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the achievement tiers and ranks reached since the last check, and announces them
    /// (<see cref="AchievementsUnlocked"/>). The first check ever records what was already reached without announcing
    /// it. Safe to run any number of times: what was saved is never saved again. Returns what was announced.
    /// </summary>
    /// <param name="causedBy">The message that asked for the check, kept with what it found.</param>
    /// <param name="cancellationToken">Stops the check.</param>
    Task<IReadOnlyList<AchievementUnlockResponse>> CheckAchievementsAsync(Guid? causedBy, CancellationToken cancellationToken);

    /// <summary>
    /// Writes what an event means for the food history, and announces it (<see cref="HistoryRecorded"/>) when the
    /// history changed. Safe to run more than once for the same message: it adds nothing the second time.
    /// </summary>
    /// <param name="moment">The event, such as a meal cooked or recipes added.</param>
    /// <param name="sourceId">The message that carried it, kept with what it records.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task RecordHistoryAsync(IKitchenMoment moment, Guid sourceId, CancellationToken cancellationToken);

    /// <summary>A recipe's reviews, newest first, with the rating they add up to.</summary>
    /// <exception cref="NotFoundException">There is no such recipe, or it has been archived.</exception>
    Task<RecipeReviewsResponse> ListReviewsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Adds a person's review of a recipe. A person can review a recipe as often as they like.</summary>
    /// <returns>The recipe's reviews and rating, with the new review.</returns>
    /// <exception cref="RuleViolationException">The stars aren't from 1 to 5, or the notes are too long.</exception>
    /// <exception cref="NotFoundException">There is no such recipe or person, or the recipe has been archived.</exception>
    Task<RecipeReviewsResponse> AddReviewAsync(Guid id, Guid userId, RecipeReviewRequest request, CancellationToken cancellationToken);

    /// <summary>Changes the stars and notes of a person's own review.</summary>
    /// <returns>The recipe's reviews and rating, with the change.</returns>
    /// <exception cref="RuleViolationException">The stars aren't from 1 to 5, or the notes are too long.</exception>
    /// <exception cref="NotAllowedException">The review is someone else's.</exception>
    /// <exception cref="NotFoundException">There is no such recipe or review, or the recipe has been archived.</exception>
    Task<RecipeReviewsResponse> UpdateReviewAsync(
        Guid id, Guid reviewId, Guid userId, RecipeReviewRequest request, CancellationToken cancellationToken);

    /// <summary>Deletes a review.</summary>
    /// <param name="id">The recipe.</param>
    /// <param name="reviewId">The review to delete.</param>
    /// <param name="userId">Who is deleting it.</param>
    /// <param name="mayRemoveAnyone">True when they may delete anyone's review, not only their own.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The recipe's reviews and rating, without it.</returns>
    /// <exception cref="NotAllowedException">The review is someone else's, and <paramref name="mayRemoveAnyone"/> is false.</exception>
    /// <exception cref="NotFoundException">There is no such recipe or review, or the recipe has been archived.</exception>
    Task<RecipeReviewsResponse> RemoveReviewAsync(
        Guid id, Guid reviewId, Guid userId, bool mayRemoveAnyone, CancellationToken cancellationToken);

    /// <summary>
    /// The household's food history, newest month first: recipes that joined or retired, what was cooked, with
    /// debuts, fan favourites, comebacks and milestone dinners picked out, reviews, big shopping hauls and people joining.
    /// </summary>
    Task<HistoryResponse> GetHistoryAsync(HistoryRequest request, CancellationToken cancellationToken);
}
